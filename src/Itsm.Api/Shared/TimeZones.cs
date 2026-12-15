namespace Itsm.Api.Shared;

/// <summary>
/// 시간대 이름(IANA, 예: "Asia/Seoul")을 TimeZoneInfo로. 브라우저가 주는 이름이 IANA라서 그대로 받는다
/// (.NET은 Windows에서도 ICU로 IANA 이름을 찾는다 — Linux App Service는 기본이 IANA).
/// </summary>
public static class TimeZones
{
    public static TimeZoneInfo? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var tz) ? tz : null;
    }

    /// <summary>사용자 시간대 → 기본 시간대 → UTC 순으로 처음 찾히는 것.</summary>
    public static TimeZoneInfo Resolve(string? userTimeZone, string? fallback) =>
        Find(userTimeZone) ?? Find(fallback) ?? TimeZoneInfo.Utc;

    /// <summary>"GMT+9", "GMT-5", "GMT+5:30" — 그 시각 기준 오프셋(서머타임 반영). 메일에서 시각 옆에 붙인다.</summary>
    public static string OffsetLabel(TimeZoneInfo tz, DateTime utc)
    {
        var offset = tz.GetUtcOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        if (offset == TimeSpan.Zero) return "GMT";
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var abs = offset.Duration();
        return abs.Minutes == 0 ? $"GMT{sign}{abs.Hours}" : $"GMT{sign}{abs.Hours}:{abs.Minutes:00}";
    }
}
