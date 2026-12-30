using Itsm.Api.Features.Sla;

namespace Itsm.Api.Tests.Sla;

/// <summary>한국 공휴일 계산과 "주말·공휴일을 뺀 시간" 계산.</summary>
public class WorkingCalendarTests
{
    private static readonly WorkingCalendar Calendar = new([]);

    /// <summary>한국 시각 → UTC.</summary>
    private static DateTime Kst(string time) =>
        DateTime.SpecifyKind(DateTime.Parse(time, System.Globalization.CultureInfo.InvariantCulture).AddHours(-9), DateTimeKind.Utc);

    private static double Hours(string from, string to, WorkingCalendar? calendar = null) =>
        (calendar ?? Calendar).Elapsed(Kst(from), Kst(to)).TotalHours;

    [Theory]
    // 2026: 3·1절(일)·부처님 오신 날(일)·광복절(토)·개천절(토) 대체. 추석 연휴 마지막 날(토)은 대체 없음.
    [InlineData(2026, "01-01 02-16 02-17 02-18 03-01 03-02 05-01 05-05 05-24 05-25 06-06 07-17 08-15 08-17 09-24 09-25 09-26 10-03 10-05 10-09 12-25")]
    // 2027: 우주항공청 월력요항의 대체공휴일(2/9, 5/3, 7/19, 8/16, 10/4, 10/11, 12/27). 현충일(일)은 대체 없음.
    [InlineData(2027, "01-01 02-06 02-07 02-08 02-09 03-01 05-01 05-03 05-05 05-13 06-06 07-17 07-19 08-15 08-16 09-14 09-15 09-16 10-03 10-04 10-09 10-11 12-25 12-27")]
    public void 공휴일과_대체공휴일을_계산한다(int year, string expected)
    {
        var actual = KoreanHolidays.ForYear(year).Keys.Order().Select(d => d.ToString("MM-dd"));
        Assert.Equal(expected, string.Join(" ", actual));
    }

    [Fact]
    public void 추석과_개천절이_겹치면_연휴_다음날이_대체공휴일이다()
    {
        Assert.Equal("추석·개천절", KoreanHolidays.ForYear(2028)[new(2028, 10, 3)].Ko);
        Assert.True(KoreanHolidays.IsHoliday(new(2028, 10, 5)));
        Assert.False(KoreanHolidays.IsHoliday(new(2028, 10, 6)));
    }

    [Fact]
    public void 지원하는_모든_해를_계산할_수_있다()
    {
        for (var year = KoreanHolidays.MinYear; year <= KoreanHolidays.MaxYear; year++)
        {
            var days = KoreanHolidays.ForYear(year);
            Assert.InRange(days.Count, 16, 27);
            Assert.All(days.Keys, d => Assert.Equal(year, d.Year));
        }
    }

    [Fact]
    public void 금요일_저녁부터_수요일_저녁까지가_72시간이다()
    {
        Assert.Equal(72, Hours("2027-01-15 18:00", "2027-01-20 18:00"));
        Assert.Equal(6, Hours("2027-01-15 18:00", "2027-01-18 00:00")); // 주말에는 흐르지 않는다
    }

    [Fact]
    public void 월요일이_공휴일이면_하루_더_늦어진다()
    {
        // 2027-08-16(월) 광복절 대체공휴일
        Assert.Equal(72, Hours("2027-08-13 18:00", "2027-08-19 18:00"));
    }

    [Fact]
    public void 추가로_등록한_휴일도_세지_않는다()
    {
        var calendar = new WorkingCalendar([new(2027, 1, 18)]);
        Assert.Equal(48, Hours("2027-01-15 18:00", "2027-01-20 18:00", calendar));
    }

    [Fact]
    public void 날짜는_한국_시간으로_나눈다()
    {
        // UTC로는 금요일 15~16시지만 한국은 이미 토요일 0~1시
        var from = new DateTime(2027, 1, 15, 15, 0, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.Zero, Calendar.Elapsed(from, from.AddHours(1)));
        Assert.Equal(TimeSpan.FromHours(1), Calendar.Elapsed(from.AddHours(-1), from));
    }

    [Fact]
    public void 주말_안에서만_흐른_시간과_거꾸로_된_구간은_0이다()
    {
        Assert.Equal(0, Hours("2027-01-16 10:00", "2027-01-17 10:00"));
        Assert.Equal(0, Hours("2027-01-20 10:00", "2027-01-19 10:00"));
    }
}
