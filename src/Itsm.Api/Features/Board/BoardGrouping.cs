using Itsm.Api.Shared;

namespace Itsm.Api.Features.Board;

/// <summary>
/// Group by가 켜졌을 때의 목록: 필터·정렬을 마친 "전체" 목록을 그룹으로 나누고, 그룹마다 앞에서부터
/// 정해진 건수만 내려준다(그룹별 "더 보기"). 그룹의 <see cref="TicketGroupDto.Count"/>는 잘리기 전 전체 건수다.
/// 페이지 번호로 자르면 큰 그룹 하나가 1페이지를 다 차지해 다른 그룹이 안 보이고 머리글 건수도 페이지 기준이 되므로
/// 이렇게 바꿨다(2026-12-17, CLAUDE.md "목록 조회 페이징/그룹핑" 참고).
/// </summary>
public static class BoardGrouping
{
    public const int DefaultGroupSize = 10;
    public const int MaxGroupSize = 500;

    /// <param name="items">필터·정렬을 마친 전체 목록. 그룹 안의 순서는 이 순서를 그대로 따른다.</param>
    /// <param name="groupBy">"status" | "priority" | "system" | "category" | "assignee" (대소문자 무관).</param>
    /// <param name="groupSize">펼치지 않은 그룹이 보여줄 건수.</param>
    /// <param name="groupLimits">"더 보기"로 펼친 그룹의 건수(그룹 key → 건수). 없는 그룹은 groupSize.</param>
    public static List<TicketGroupDto> Build(
        IReadOnlyList<TicketListItemDto> items,
        string groupBy,
        int groupSize,
        IReadOnlyDictionary<string, int>? groupLimits = null)
    {
        var size = Clamp(groupSize);

        var groups = groupBy.ToLowerInvariant() switch
        {
            // 상태는 처리 흐름 순서(enum 순서), 우선순위는 긴급 먼저, 시스템·카테고리는 관리자가 정한 표시 순서.
            "status" => items.GroupBy(i => i.Status).OrderBy(g => g.Key)
                .Select(g => Group(g.Key.ToString(), EnumLabels.Status[g.Key].Current, g)),
            "priority" => items.GroupBy(i => i.Priority).OrderByDescending(g => g.Key)
                .Select(g => Group(g.Key.ToString(), EnumLabels.Priority[g.Key].Current, g)),
            // 시스템·카테고리 key는 id, 라벨은 관리자가 입력한 이름 그대로(번역하지 않음).
            "system" => items.GroupBy(i => i.SystemId)
                .OrderBy(g => g.First().SystemSortOrder).ThenBy(g => g.Key)
                .Select(g => Group(g.Key.ToString(), g.First().SystemName, g)),
            "category" => items.GroupBy(i => i.CategoryId)
                .OrderBy(g => g.First().CategorySortOrder).ThenBy(g => g.Key)
                .Select(g => Group(g.Key.ToString(), g.First().CategoryName, g)),
            // 담당자: 미배정을 맨 앞(손이 필요한 티켓), 나머지는 이름순. 대표 담당자 기준.
            "assignee" => items.GroupBy(i => i.PrimaryAssignee?.UserId ?? 0)
                .OrderBy(g => g.Key == 0 ? 0 : 1)
                .ThenBy(g => g.Key == 0 ? "" : g.First().PrimaryAssignee!.Name, StringComparer.CurrentCulture)
                .Select(g => g.Key == 0
                    ? Group("unassigned", "미배정", g)
                    : Group(g.Key.ToString(), g.First().PrimaryAssignee!.Name, g)),
            _ => throw new ArgumentOutOfRangeException(nameof(groupBy), groupBy, null),
        };

        return groups.Select(g =>
        {
            var limit = groupLimits?.TryGetValue(g.Key, out var l) == true ? Clamp(l) : size;
            g.Items = g.Items.Take(limit).ToList();
            return g;
        }).ToList();
    }

    public static bool IsGrouped(string? groupBy) =>
        groupBy?.ToLowerInvariant() is "status" or "priority" or "system" or "category" or "assignee";

    /// <summary>"Received:30,InProgress:50" → 사전. 형식이 틀린 항목은 false.</summary>
    public static bool TryParseLimits(string? raw, out Dictionary<string, int> limits)
    {
        limits = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw))
            return true;

        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var idx = part.LastIndexOf(':');
            if (idx <= 0 || !int.TryParse(part[(idx + 1)..], out var n) || n < 1)
                return false;
            limits[part[..idx]] = n;
        }
        return true;
    }

    private static int Clamp(int n) => n < 1 ? DefaultGroupSize : Math.Min(n, MaxGroupSize);

    private static TicketGroupDto Group(string key, string label, IEnumerable<TicketListItemDto> items)
    {
        var list = items.ToList();
        return new TicketGroupDto { Key = key, Label = label, Count = list.Count, Items = list };
    }
}
