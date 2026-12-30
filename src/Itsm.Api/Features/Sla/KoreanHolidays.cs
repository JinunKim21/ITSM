using System.Collections.Concurrent;
using System.Globalization;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Sla;

/// <summary>
/// 한국 법정 공휴일과 대체공휴일을 연도별로 계산한다(「관공서의 공휴일에 관한 규정」, 2026-05-01 시행 기준).
/// 음력 명절은 KoreanLunisolarCalendar로 구하므로 해마다 등록할 필요가 없다.
/// 선거일·임시공휴일은 규칙으로 정해지지 않아 넣지 않는다 — 관리자 페이지의 추가 휴일로 등록한다.
/// 법이 바뀌면 이 파일만 고치면 된다.
/// </summary>
public static class KoreanHolidays
{
    /// <summary>계산할 수 있는 연도. 아래쪽은 지금 규칙이 시작된 해, 위쪽은 .NET 음력 달력의 한계.</summary>
    public const int MinYear = 2026;
    public const int MaxYear = 2050;

    private static readonly KoreanLunisolarCalendar Lunar = new();
    private static readonly ConcurrentDictionary<int, IReadOnlyDictionary<DateOnly, LocalizedText>> Cache = new();

    /// <summary>대체공휴일이 생기는 조건.</summary>
    private enum Substitute
    {
        /// <summary>없음 — 새해 첫날, 현충일.</summary>
        None,
        /// <summary>토·일요일이나 다른 공휴일과 겹치면.</summary>
        Weekend,
        /// <summary>일요일이나 다른 공휴일과 겹치면(토요일은 아님) — 설·추석 연휴.</summary>
        SundayOnly
    }

    private sealed record Entry(DateOnly Date, LocalizedText Name, Substitute Rule);

    public static bool IsHoliday(DateOnly date) => ForYear(date.Year).ContainsKey(date);

    /// <summary>그 해의 공휴일(날짜 → 이름). 계산 범위를 벗어난 연도는 빈 목록.</summary>
    public static IReadOnlyDictionary<DateOnly, LocalizedText> ForYear(int year) =>
        year is < MinYear or > MaxYear
            ? new Dictionary<DateOnly, LocalizedText>()
            : Cache.GetOrAdd(year, Build);

    private static IReadOnlyDictionary<DateOnly, LocalizedText> Build(int year)
    {
        var seollal = LunarDate(year, 1, 1);
        var chuseok = LunarDate(year, 8, 15);

        Entry[] entries =
        [
            new(new(year, 1, 1), new("새해 첫날", "New Year's Day"), Substitute.None),
            new(seollal.AddDays(-1), new("설날 연휴", "Lunar New Year holiday"), Substitute.SundayOnly),
            new(seollal, new("설날", "Lunar New Year"), Substitute.SundayOnly),
            new(seollal.AddDays(1), new("설날 연휴", "Lunar New Year holiday"), Substitute.SundayOnly),
            new(new(year, 3, 1), new("3·1절", "Independence Movement Day"), Substitute.Weekend),
            new(new(year, 5, 1), new("노동절", "Labor Day"), Substitute.Weekend),
            new(new(year, 5, 5), new("어린이날", "Children's Day"), Substitute.Weekend),
            new(LunarDate(year, 4, 8), new("부처님 오신 날", "Buddha's Birthday"), Substitute.Weekend),
            new(new(year, 6, 6), new("현충일", "Memorial Day"), Substitute.None),
            new(new(year, 7, 17), new("제헌절", "Constitution Day"), Substitute.Weekend),
            new(new(year, 8, 15), new("광복절", "Liberation Day"), Substitute.Weekend),
            new(chuseok.AddDays(-1), new("추석 연휴", "Chuseok holiday"), Substitute.SundayOnly),
            new(chuseok, new("추석", "Chuseok"), Substitute.SundayOnly),
            new(chuseok.AddDays(1), new("추석 연휴", "Chuseok holiday"), Substitute.SundayOnly),
            new(new(year, 10, 3), new("개천절", "National Foundation Day"), Substitute.Weekend),
            new(new(year, 10, 9), new("한글날", "Hangeul Day"), Substitute.Weekend),
            new(new(year, 12, 25), new("성탄절", "Christmas Day"), Substitute.Weekend),
        ];

        var byDate = entries.GroupBy(e => e.Date).OrderBy(g => g.Key).ToList();
        var result = byDate.ToDictionary(
            g => g.Key,
            g => new LocalizedText(string.Join("·", g.Select(e => e.Name.Ko)), string.Join(" / ", g.Select(e => e.Name.En))));

        // 겹친 날마다 그 뒤의 첫 번째 "주말도 공휴일도 아닌 날"이 대체공휴일이 된다.
        foreach (var group in byDate)
        {
            var overlaps = group.Count() > 1;
            var needed = group.FirstOrDefault(e => e.Rule switch
            {
                Substitute.Weekend => overlaps || IsWeekend(e.Date),
                Substitute.SundayOnly => overlaps || e.Date.DayOfWeek == DayOfWeek.Sunday,
                _ => false
            });
            if (needed == null) continue;

            var day = group.Key.AddDays(1);
            while (IsWeekend(day) || result.ContainsKey(day)) day = day.AddDays(1);
            result[day] = new($"대체공휴일({needed.Name.Ko})", $"Substitute holiday ({needed.Name.En})");
        }

        return result;
    }

    public static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>음력 날짜를 양력으로. 앞에 윤달이 있으면 .NET의 월 번호가 하나 밀리는 것을 보정한다.</summary>
    private static DateOnly LunarDate(int year, int month, int day)
    {
        var leapMonth = Lunar.GetLeapMonth(year); // 윤달의 월 번호(윤4월이면 5), 없으면 0
        var calendarMonth = leapMonth > 0 && month >= leapMonth ? month + 1 : month;
        return DateOnly.FromDateTime(Lunar.ToDateTime(year, calendarMonth, day, 0, 0, 0, 0));
    }
}
