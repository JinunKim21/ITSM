namespace Itsm.Api.Features.Sla;

/// <summary>
/// SLA와 자동 종료가 시간을 세는 달력(2026-12-30, 사용자 결정): 하루는 24시간으로 세되
/// 토·일요일, 한국 공휴일, 관리자가 등록한 휴일은 하루 전체를 세지 않는다. 근무시간은 따지지 않는다.
/// 날짜 경계는 요청자가 어느 나라에 있든 한국 시간이다.
/// </summary>
public sealed class WorkingCalendar
{
    /// <summary>한국 시간(서머타임 없음).</summary>
    private static readonly TimeSpan KoreaOffset = TimeSpan.FromHours(9);

    private readonly HashSet<DateOnly> _extraHolidays;

    public WorkingCalendar(IEnumerable<DateOnly> extraHolidays) => _extraHolidays = [.. extraHolidays];

    public bool IsDayOff(DateOnly koreanDate) =>
        KoreanHolidays.IsWeekend(koreanDate) || KoreanHolidays.IsHoliday(koreanDate) || _extraHolidays.Contains(koreanDate);

    /// <summary>두 UTC 시각 사이에서 쉬는 날을 뺀 시간. to가 from보다 빠르면 0.</summary>
    public TimeSpan Elapsed(DateTime fromUtc, DateTime toUtc)
    {
        var cursor = fromUtc + KoreaOffset;
        var end = toUtc + KoreaOffset;
        var total = TimeSpan.Zero;

        while (cursor < end)
        {
            var nextDay = cursor.Date.AddDays(1);
            var until = nextDay < end ? nextDay : end;
            if (!IsDayOff(DateOnly.FromDateTime(cursor))) total += until - cursor;
            cursor = until;
        }

        return total;
    }
}
