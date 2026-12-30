using Itsm.Api.Features.Sla;

namespace Itsm.Api.Tests.Infrastructure;

/// <summary>SLA 테스트용 시각. SLA는 주말·공휴일을 세지 않으므로 UtcNow.AddHours(-n)을 쓰면 실행하는 요일에 따라 결과가 달라진다.</summary>
public static class WorkingTime
{
    private static readonly TimeSpan Korea = TimeSpan.FromHours(9);

    /// <summary>지금부터 거슬러 "쉬는 날을 뺀 시간"이 hours가 되는 UTC 시각.</summary>
    public static DateTime HoursAgo(double hours)
    {
        var calendar = new WorkingCalendar([]);
        var remaining = TimeSpan.FromHours(hours);
        var cursor = DateTime.UtcNow + Korea;

        while (remaining > TimeSpan.Zero)
        {
            // 자정이면 그 전날로 본다.
            var dayStart = cursor.AddTicks(-1).Date;
            if (!calendar.IsDayOff(DateOnly.FromDateTime(dayStart)))
            {
                var available = cursor - dayStart;
                if (available >= remaining) return cursor - remaining - Korea;
                remaining -= available;
            }
            cursor = dayStart;
        }

        return cursor - Korea;
    }
}
