using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Sla;

/// <summary>
/// Resolved 상태 티켓 중 SlaPolicy.AutoCloseDaysAfterResolved(Type+Priority 기준)를 초과한 것을
/// 주기적으로 찾아 Closed로 전환하는 배치. 지금은 간단한 BackgroundService로 구현했지만,
/// 실제 배포 시엔 Hangfire/Quartz.NET 도입을 고려할 수 있다 (CLAUDE.md 메모 참고).
/// </summary>
public class AutoCloseBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AutoCloseBackgroundService> _logger;

    public AutoCloseBackgroundService(IServiceScopeFactory scopeFactory, ILogger<AutoCloseBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 기동 직후 바로 한 번 실행하고, 이후 Interval마다 반복.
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
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.UtcNow;

        var slaPolicies = await db.SlaPolicies.AsNoTracking().ToListAsync(ct);
        var policyLookup = slaPolicies.ToDictionary(p => (p.Type, p.Priority));

        var resolvedTickets = await db.Tickets
            .Include(t => t.Assignees)
            .Where(t => t.Status == TicketStatus.Resolved && t.ResolvedAt != null)
            .ToListAsync(ct);

        var toClose = resolvedTickets
            .Where(t => policyLookup.TryGetValue((t.Type, t.Priority), out var policy)
                        && t.ResolvedAt!.Value.AddDays(policy.AutoCloseDaysAfterResolved) <= now)
            .ToList();

        if (toClose.Count == 0)
        {
            _logger.LogDebug("자동 종료 대상 티켓 없음.");
            return;
        }

        foreach (var ticket in toClose)
        {
            // 시스템(무인) 액션이지만 TicketStatusEvent.ChangedById는 필수 FK라 자연인 사용자가 필요하다.
            // Entra ID 연동 전이라 "system" 사용자를 별도로 만들지 않고, 대표 담당자 -> 요청자 순으로 대체한다.
            // TODO: Entra ID 연동 이후에는 전용 시스템 계정을 두는 것을 고려.
            var actorId = ticket.Assignees.FirstOrDefault(a => a.IsPrimary)?.UserId
                          ?? ticket.Assignees.FirstOrDefault()?.UserId
                          ?? ticket.RequesterId;

            var policy = policyLookup[(ticket.Type, ticket.Priority)];

            db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticket.Id,
                FromStatus = TicketStatus.Resolved,
                ToStatus = TicketStatus.Closed,
                ChangedById = actorId,
                Reason = $"SLA 정책에 따른 자동 종료 (해결 후 {policy.AutoCloseDaysAfterResolved}일 경과)",
                CreatedAt = now
            });

            ticket.Status = TicketStatus.Closed;
            ticket.ClosedAt = now;
            ticket.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("자동 종료 배치: {Count}건 Closed로 전환됨.", toClose.Count);
    }
}
