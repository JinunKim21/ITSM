using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Sla;

/// <summary>
/// SLA 정지 누적 시간과 SLA 초과 여부 계산.
/// 정지 시간은 컬럼에 캐싱하지 않고 TicketStatusEvent(IsSlaPauseEvent=true) 로그에서 매번 계산한다
/// (이벤트 소싱 — CLAUDE.md "핑퐁/SLA 정지 로직 설계 의도" 참고).
/// </summary>
public interface ISlaCalculator
{
    /// <param name="asOf">정지 중인 상태로 아직 재개 이벤트가 없을 때 "지금"으로 볼 시각. 기본 UtcNow.</param>
    Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime? asOf = null, CancellationToken ct = default);

    /// <summary>여러 티켓의 정지 시간을 한 번의 쿼리로 계산(목록 조회용). 정지 이력이 없는 티켓은 키가 없다.</summary>
    Task<Dictionary<int, TimeSpan>> GetPausedDurationsAsync(List<int> ticketIds, DateTime asOf, CancellationToken ct = default);

    /// <summary>(CategoryId, Priority) → SlaPolicy 조회 테이블.</summary>
    Task<Dictionary<(int CategoryId, TicketPriority Priority), SlaPolicy>> GetPolicyLookupAsync(CancellationToken ct = default);
}

public class SlaCalculator : ISlaCalculator
{
    private readonly AppDbContext _db;

    public SlaCalculator(AppDbContext db)
    {
        _db = db;
    }

    public async Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime? asOf = null, CancellationToken ct = default)
    {
        var events = await _db.TicketStatusEvents
            .Where(e => e.TicketId == ticketId && e.IsSlaPauseEvent)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

        return PairPauseEvents(events, asOf ?? DateTime.UtcNow);
    }

    public async Task<Dictionary<int, TimeSpan>> GetPausedDurationsAsync(List<int> ticketIds, DateTime asOf, CancellationToken ct = default)
    {
        if (ticketIds.Count == 0) return new Dictionary<int, TimeSpan>();

        var events = await _db.TicketStatusEvents
            .Where(e => ticketIds.Contains(e.TicketId) && e.IsSlaPauseEvent)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

        return events
            .GroupBy(e => e.TicketId)
            .ToDictionary(g => g.Key, g => PairPauseEvents(g, asOf));
    }

    public async Task<Dictionary<(int CategoryId, TicketPriority Priority), SlaPolicy>> GetPolicyLookupAsync(CancellationToken ct = default)
    {
        var policies = await _db.SlaPolicies.AsNoTracking().ToListAsync(ct);
        return policies.ToDictionary(p => (p.CategoryId, p.Priority));
    }

    /// <summary>
    /// SlaPolicy(카테고리+우선순위) 기준 해결 목표 시간 대비, 정지 시간을 제외한 경과 시간이 초과했는지.
    /// - Closed 티켓은 더 이상 SLA 초과 여부를 추적하지 않는다(항상 false).
    /// - Resolved 티켓은 ResolvedAt까지의 경과 시간으로 "제때 해결했는지"를 판단한다.
    /// - 그 외(진행 중/재오픈) 티켓은 지금(now)까지의 경과 시간으로 판단한다.
    /// 해당 카테고리+우선순위 조합에 정책이 없으면 판단 불가로 보고 false.
    /// </summary>
    public static bool ComputeIsOverdue(Ticket t, TimeSpan pausedDuration, Dictionary<(int CategoryId, TicketPriority Priority), SlaPolicy> slaPolicies)
    {
        if (t.Status == TicketStatus.Closed) return false;
        if (!slaPolicies.TryGetValue((t.CategoryId, t.Priority), out var policy)) return false;

        var endTime = t.Status == TicketStatus.Resolved ? (t.ResolvedAt ?? DateTime.UtcNow) : DateTime.UtcNow;
        var elapsed = endTime - t.CreatedAt - pausedDuration;

        return elapsed > TimeSpan.FromHours(policy.ResolutionHours);
    }

    /// <summary>
    /// IsSlaPauseEvent=true 이벤트들을 시간순으로 페어링한다.
    /// PingPongReason != null인 이벤트 = 정지 시작, PingPongReason == null인 이벤트 = 재개.
    /// 마지막 정지가 아직 재개되지 않았다면 asOf까지를 정지 시간으로 계산한다.
    /// </summary>
    private static TimeSpan PairPauseEvents(IEnumerable<TicketStatusEvent> pauseEventsAnyOrder, DateTime asOf)
    {
        var total = TimeSpan.Zero;
        DateTime? pauseStart = null;

        foreach (var e in pauseEventsAnyOrder.OrderBy(e => e.CreatedAt))
        {
            if (e.PingPongReason != null)
            {
                pauseStart ??= e.CreatedAt; // 이미 정지 중이면 중복 시작 이벤트는 무시(데이터 이상 방어)
            }
            else if (pauseStart != null)
            {
                total += e.CreatedAt - pauseStart.Value;
                pauseStart = null;
            }
        }

        if (pauseStart != null && asOf > pauseStart.Value)
            total += asOf - pauseStart.Value;

        return total;
    }
}
