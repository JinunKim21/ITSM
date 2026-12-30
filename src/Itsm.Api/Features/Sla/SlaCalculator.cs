using System.Linq.Expressions;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Sla;

/// <summary>
/// SLA 정지 누적 시간과 SLA 초과 여부 계산.
/// 정지 시간 = 지연 사유(핑퐁)가 걸려 있던 시간 + 해결됨 → 재오픈 사이의 시간(처리할 일이 없던 기간).
/// 경과 시간도 정지 시간도 주말·공휴일을 뺀 시간(WorkingCalendar)으로 센다 — 한쪽만 빼면 주말에 걸친 정지가 두 번 빠진다.
/// 컬럼에 캐싱하지 않고 TicketStatusEvent 로그에서 매번 계산한다
/// (이벤트 소싱 — CLAUDE.md "핑퐁/SLA 정지 로직 설계 의도" 참고).
/// </summary>
public interface ISlaCalculator
{
    /// <summary>지금 등록된 휴일로 만든 달력. 한 번 불러 아래 계산들에 같이 넘긴다.</summary>
    Task<WorkingCalendar> GetCalendarAsync(CancellationToken ct = default);

    /// <param name="asOf">정지 중인 상태로 아직 재개 이벤트가 없을 때 "지금"으로 볼 시각.</param>
    Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime asOf, WorkingCalendar calendar, CancellationToken ct = default);

    /// <summary>여러 티켓의 정지 시간을 한 번의 쿼리로 계산(목록 조회용). 정지 이력이 없는 티켓은 키가 없다.</summary>
    Task<Dictionary<int, TimeSpan>> GetPausedDurationsAsync(List<int> ticketIds, DateTime asOf, WorkingCalendar calendar, CancellationToken ct = default);

    /// <summary>CategoryId → SlaPolicy 조회 테이블.</summary>
    Task<Dictionary<int, SlaPolicy>> GetPolicyLookupAsync(CancellationToken ct = default);
}

public class SlaCalculator : ISlaCalculator
{
    private readonly AppDbContext _db;

    public SlaCalculator(AppDbContext db)
    {
        _db = db;
    }

    public async Task<WorkingCalendar> GetCalendarAsync(CancellationToken ct = default) =>
        new(await _db.Holidays.AsNoTracking().Select(h => h.Date).ToListAsync(ct));

    public async Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime asOf, WorkingCalendar calendar, CancellationToken ct = default)
    {
        var events = await _db.TicketStatusEvents
            .Where(e => e.TicketId == ticketId)
            .Where(IsSlaClockEvent)
            .ToListAsync(ct);

        return SumPausedTime(events, asOf, calendar);
    }

    public async Task<Dictionary<int, TimeSpan>> GetPausedDurationsAsync(List<int> ticketIds, DateTime asOf, WorkingCalendar calendar, CancellationToken ct = default)
    {
        if (ticketIds.Count == 0) return new Dictionary<int, TimeSpan>();

        var events = await _db.TicketStatusEvents
            .Where(e => ticketIds.Contains(e.TicketId))
            .Where(IsSlaClockEvent)
            .ToListAsync(ct);

        return events
            .GroupBy(e => e.TicketId)
            .ToDictionary(g => g.Key, g => SumPausedTime(g, asOf, calendar));
    }

    public async Task<Dictionary<int, SlaPolicy>> GetPolicyLookupAsync(CancellationToken ct = default)
    {
        var policies = await _db.SlaPolicies.AsNoTracking().ToListAsync(ct);
        return policies.ToDictionary(p => p.CategoryId);
    }

    /// <summary>
    /// SlaPolicy(카테고리별) 기준 해결 목표 시간 대비, 주말·공휴일과 정지 시간을 제외한 경과 시간이 초과했는지.
    /// - Closed 티켓은 더 이상 SLA 초과 여부를 추적하지 않는다(항상 false).
    /// - Resolved 티켓은 ResolvedAt까지의 경과 시간으로 "제때 해결했는지"를 판단한다.
    /// - 그 외(진행 중/재오픈) 티켓은 지금(now)까지의 경과 시간으로 판단한다.
    ///   재오픈 전 해결 상태였던 시간은 pausedDuration에 들어 있어 빠진다.
    /// 해당 카테고리에 정책이 없으면 판단 불가로 보고 false.
    /// </summary>
    public static bool ComputeIsOverdue(Ticket t, TimeSpan pausedDuration, Dictionary<int, SlaPolicy> slaPolicies, WorkingCalendar calendar)
    {
        if (t.Status == TicketStatus.Closed) return false;
        if (!slaPolicies.TryGetValue(t.CategoryId, out var policy)) return false;

        var endTime = t.Status == TicketStatus.Resolved ? (t.ResolvedAt ?? DateTime.UtcNow) : DateTime.UtcNow;
        var elapsed = calendar.Elapsed(t.CreatedAt, endTime) - pausedDuration;

        return elapsed > TimeSpan.FromHours(policy.ResolutionHours);
    }

    /// <summary>SLA 시간 계산에 필요한 이벤트: 핑퐁 정지/재개, 해결됨으로 전이, 재오픈.</summary>
    private static readonly Expression<Func<TicketStatusEvent, bool>> IsSlaClockEvent = e =>
        e.IsSlaPauseEvent || e.ToStatus == TicketStatus.Resolved || e.ToStatus == TicketStatus.Reopened;

    /// <summary>
    /// 핑퐁 정지 시간과 해결 상태였던 시간의 합. 해결됨으로 갈 때 핑퐁은 자동 해제되고
    /// 핑퐁은 처리중에서만 걸 수 있으므로 두 구간은 겹치지 않는다.
    /// </summary>
    private static TimeSpan SumPausedTime(IEnumerable<TicketStatusEvent> events, DateTime asOf, WorkingCalendar calendar)
    {
        var list = events.ToList();
        return PairPauseEvents(list.Where(e => e.IsSlaPauseEvent), asOf, calendar)
             + SumResolvedUntilReopened(list.Where(e => !e.IsSlaPauseEvent), calendar);
    }

    /// <summary>
    /// 해결됨 → 재오픈 구간의 합(여러 번이면 모두). 아직 재오픈되지 않은 마지막 해결 구간은 넣지 않는다 —
    /// 해결됨 티켓은 ComputeIsOverdue가 ResolvedAt까지만 세므로 여기서도 빼면 두 번 빼게 된다.
    /// </summary>
    private static TimeSpan SumResolvedUntilReopened(IEnumerable<TicketStatusEvent> transitions, WorkingCalendar calendar)
    {
        var total = TimeSpan.Zero;
        DateTime? resolvedAt = null;

        foreach (var e in transitions.OrderBy(e => e.CreatedAt))
        {
            if (e.ToStatus == TicketStatus.Resolved)
            {
                resolvedAt = e.CreatedAt;
            }
            else if (e.ToStatus == TicketStatus.Reopened && resolvedAt != null)
            {
                total += calendar.Elapsed(resolvedAt.Value, e.CreatedAt);
                resolvedAt = null;
            }
        }

        return total;
    }

    /// <summary>
    /// IsSlaPauseEvent=true 이벤트들을 시간순으로 페어링한다.
    /// PingPongReason != null인 이벤트 = 정지 시작, PingPongReason == null인 이벤트 = 재개.
    /// 마지막 정지가 아직 재개되지 않았다면 asOf까지를 정지 시간으로 계산한다.
    /// </summary>
    private static TimeSpan PairPauseEvents(IEnumerable<TicketStatusEvent> pauseEventsAnyOrder, DateTime asOf, WorkingCalendar calendar)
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
                total += calendar.Elapsed(pauseStart.Value, e.CreatedAt);
                pauseStart = null;
            }
        }

        if (pauseStart != null && asOf > pauseStart.Value)
            total += calendar.Elapsed(pauseStart.Value, asOf);

        return total;
    }
}
