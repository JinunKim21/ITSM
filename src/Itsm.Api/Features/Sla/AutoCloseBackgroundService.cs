using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Admin;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Sla;

/// <summary>
/// Resolved 상태 티켓 중 SlaPolicy.AutoCloseDaysAfterResolved(카테고리별)를 초과한 것을(주말·공휴일은 세지 않음 — WorkingCalendar)
/// 주기적으로 찾아 Closed로 전환하는 배치. 지금은 간단한 BackgroundService로 구현했지만,
/// 실제 배포 시엔 Hangfire/Quartz.NET 도입을 고려할 수 있다 (CLAUDE.md 메모 참고).
/// </summary>
public class AutoCloseBackgroundService : BackgroundService
{
    /// <summary>설정을 읽지 못할 때 쓰는 주기.</summary>
    private static readonly TimeSpan FallbackInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AutoCloseBackgroundService> _logger;

    public AutoCloseBackgroundService(IServiceScopeFactory scopeFactory, ILogger<AutoCloseBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 기동 직후 바로 한 번 실행하고, 이후 관리자 설정(AutoClose.IntervalMinutes)의 주기마다 반복.
        // 주기는 매번 다시 읽으므로 관리자가 바꾸면 지금 대기가 끝난 다음 주기부터 적용된다.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "자동 종료 배치 실행 중 오류가 발생했습니다.");
            }

            try
            {
                await Task.Delay(await GetIntervalAsync(stoppingToken), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<TimeSpan> GetIntervalAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<IAppSettings>();
            return TimeSpan.FromMinutes(await settings.GetIntAsync(AppSettingDefinitions.AutoCloseIntervalMinutes, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "자동 종료 주기 설정을 읽지 못해 기본 주기({Interval})를 씁니다.", FallbackInterval);
            return FallbackInterval;
        }
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.UtcNow;

        var slaPolicies = await db.SlaPolicies.AsNoTracking().ToListAsync(ct);
        var calendar = await new SlaCalculator(db).GetCalendarAsync(ct);
        var policyLookup = slaPolicies.ToDictionary(p => p.CategoryId);

        var resolvedTickets = await db.Tickets
            .AsNoTracking()
            .Where(t => t.Status == TicketStatus.Resolved && t.ResolvedAt != null)
            .Select(t => new { t.Id, t.CategoryId, t.ResolvedAt })
            .ToListAsync(ct);

        var candidateIds = resolvedTickets
            .Where(t => IsDue(t.CategoryId, t.ResolvedAt))
            .Select(t => t.Id)
            .ToList();

        if (candidateIds.Count == 0)
        {
            _logger.LogDebug("자동 종료 대상 티켓 없음.");
            return;
        }

        // 티켓마다 따로 읽고 따로 저장한다. 후보를 고른 뒤 저장하기 전에 사용자가 같은 티켓을
        // 재오픈하는 등 수정하면 RowVersion 충돌이 나는데, 그 티켓만 건너뛰고 나머지는 계속 닫는다
        // (예전에는 한 번에 저장해서, 그 사이 재오픈된 티켓을 Closed로 덮어쓸 수 있었다).
        var closed = 0;
        var skipped = 0;
        foreach (var ticketId in candidateIds)
        {
            db.ChangeTracker.Clear();

            var ticket = await db.Tickets
                .Include(t => t.Assignees)
                .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

            // 후보를 고른 뒤 이미 상태가 바뀌었으면 대상이 아니다.
            if (ticket is not { Status: TicketStatus.Resolved } || !IsDue(ticket.CategoryId, ticket.ResolvedAt))
            {
                skipped++;
                continue;
            }

            // 시스템(무인) 액션이지만 TicketStatusEvent.ChangedById는 필수 FK라 자연인 사용자가 필요하다.
            // Entra ID 연동 전이라 "system" 사용자를 별도로 만들지 않고, 대표 담당자 -> 요청자 순으로 대체한다.
            // TODO: Entra ID 연동 이후에는 전용 시스템 계정을 두는 것을 고려.
            var actorId = ticket.Assignees.FirstOrDefault(a => a.IsPrimary)?.UserId
                          ?? ticket.Assignees.FirstOrDefault()?.UserId
                          ?? ticket.RequesterId;

            var policy = policyLookup[ticket.CategoryId];

            db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticket.Id,
                FromStatus = TicketStatus.Resolved,
                ToStatus = TicketStatus.Closed,
                ChangedById = actorId,
                Reason = $"SLA 정책에 따른 자동 종료 (해결 후 {policy.AutoCloseDaysAfterResolved}일 경과)",
                SystemReason = SystemReason.AutoClosed,
                SystemReasonValue = policy.AutoCloseDaysAfterResolved,
                CreatedAt = now
            });

            ticket.Status = TicketStatus.Closed;
            ticket.ClosedAt = now;
            ticket.UpdatedAt = now;

            try
            {
                await db.SaveChangesAsync(ct);
                closed++;
            }
            catch (DbUpdateConcurrencyException)
            {
                // 그 사이 다른 사용자가 이 티켓을 수정했다. 건너뛰고, 여전히 대상이면 다음 주기에 다시 닫는다.
                _logger.LogInformation("자동 종료 건너뜀(동시 수정 충돌): TicketId={TicketId}", ticketId);
                skipped++;
            }
        }

        db.ChangeTracker.Clear();
        _logger.LogInformation("자동 종료 배치: {Closed}건 Closed로 전환, {Skipped}건 건너뜀.", closed, skipped);

        bool IsDue(int categoryId, DateTime? resolvedAt) =>
            resolvedAt != null
            && policyLookup.TryGetValue(categoryId, out var policy)
            && calendar.Elapsed(resolvedAt.Value, now) >= TimeSpan.FromDays(policy.AutoCloseDaysAfterResolved);
    }
}
