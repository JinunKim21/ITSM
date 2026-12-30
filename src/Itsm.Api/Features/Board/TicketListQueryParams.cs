using Itsm.Api.Domain;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Board;

/// <summary>
/// GET /api/tickets의 쿼리스트링 원본(<c>[FromQuery]</c>로 바인딩). 콤마 구분 리스트 등은 모델 바인딩으로 바로 안 되므로
/// <see cref="TryBuild"/>가 파싱해 <see cref="TicketListQuery"/>로 만든다.
/// 게시판 목록(BoardController)과 내보내기(ExportController)가 같은 조건을 받도록 공용.
/// </summary>
public class TicketListQueryParams
{
    public string? Status { get; set; }
    public string? SystemId { get; set; }
    public string? CategoryId { get; set; }
    public int? AssigneeId { get; set; }
    public int? RequesterId { get; set; }
    public int? ObserverId { get; set; }
    public bool? PingPongOnly { get; set; }
    public bool? IncludeAllClosed { get; set; }
    public string? SlaState { get; set; }
    public string? Search { get; set; }
    public string? GroupBy { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int GroupSize { get; set; } = BoardGrouping.DefaultGroupSize;
    public string? GroupLimits { get; set; }

    /// <summary>파싱 실패면 false + 사용자용 오류 문구.</summary>
    public bool TryBuild(out TicketListQuery query, out string? error)
    {
        query = new TicketListQuery();

        if (!TryParseEnumList<TicketStatus>(Status, out var statusList, out error)) return false;
        if (!TryParseIntList(SystemId, "systemId", out var systemIds, out error)) return false;
        if (!TryParseIntList(CategoryId, "categoryId", out var categoryIds, out error)) return false;
        if (!BoardGrouping.TryParseLimits(GroupLimits, out var limits))
        {
            error = Messages.InvalidGroupLimits;
            return false;
        }

        query = new TicketListQuery
        {
            Status = statusList,
            SystemIds = systemIds,
            CategoryIds = categoryIds,
            AssigneeId = AssigneeId,
            RequesterId = RequesterId,
            ObserverId = ObserverId,
            PingPongOnly = PingPongOnly,
            IncludeAllClosed = IncludeAllClosed == true,
            SlaState = SlaState,
            Search = Search,
            GroupBy = GroupBy ?? "none",
            SortBy = SortBy ?? "updatedAt",
            SortDir = SortDir ?? "desc",
            Page = Page,
            PageSize = PageSize,
            GroupSize = GroupSize,
            GroupLimits = limits
        };
        return true;
    }

    /// <summary>"3,5" 형태의 콤마 구분 id 목록(시스템·카테고리 필터, 내보내기의 ids).</summary>
    public static bool TryParseIntList(string? raw, string name, out List<int>? result, out string? error)
    {
        result = null;
        error = null;

        if (string.IsNullOrWhiteSpace(raw))
            return true;

        var values = new List<int>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, out var parsed))
            {
                error = Messages.InvalidEnumValue(part, name);
                return false;
            }
            values.Add(parsed);
        }

        result = values;
        return true;
    }

    /// <summary>"InProgress,Triage" 형태의 콤마 구분 쿼리스트링을 enum 리스트로 파싱.</summary>
    private static bool TryParseEnumList<TEnum>(string? raw, out List<TEnum>? result, out string? error)
        where TEnum : struct, Enum
    {
        result = null;
        error = null;

        if (string.IsNullOrWhiteSpace(raw))
            return true;

        var values = new List<TEnum>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<TEnum>(part, ignoreCase: true, out var parsed))
            {
                error = Messages.InvalidEnumValue(part, typeof(TEnum).Name);
                return false;
            }
            values.Add(parsed);
        }

        result = values;
        return true;
    }
}
