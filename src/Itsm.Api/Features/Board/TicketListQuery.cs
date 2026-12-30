using Itsm.Api.Domain;

namespace Itsm.Api.Features.Board;

/// <summary>
/// GET /api/tickets 쿼리 파라미터를 담는 서버측 모델. 컨트롤러가 원본 쿼리스트링(콤마 구분 리스트 등)을
/// 파싱해서 채운 뒤 BoardService로 넘긴다.
/// </summary>
public class TicketListQuery
{
    /// <summary>이 티켓들만(내보내기의 "선택한 티켓"). 게시판 화면은 쓰지 않는다.</summary>
    public List<int>? Ids { get; set; }

    public List<TicketStatus>? Status { get; set; }
    /// <summary>시스템 id 목록(쿼리스트링 systemId=1,2). 이 중 하나인 티켓만.</summary>
    public List<int>? SystemIds { get; set; }

    /// <summary>카테고리 id 목록(쿼리스트링 categoryId=3).</summary>
    public List<int>? CategoryIds { get; set; }
    public int? AssigneeId { get; set; }

    /// <summary>이 사용자가 요청자인 티켓만("내 요청" 탭).</summary>
    public int? RequesterId { get; set; }

    /// <summary>이 사용자가 참조자로 걸린 티켓만.</summary>
    public int? ObserverId { get; set; }
    public bool? PingPongOnly { get; set; }

    /// <summary>
    /// false(기본)면 종료(Closed) 티켓은 종료된 지 <see cref="RecentClosedDays"/>일 이내인 것만 준다 — 오래된 종료 티켓까지
    /// 30초마다 전부 읽지 않게. true면 종료 티켓 전부(게시판 "종료" 탭).
    /// </summary>
    public bool IncludeAllClosed { get; set; }

    /// <summary>기본 조회에서 종료 티켓을 보여 주는 기간(일).</summary>
    public const int RecentClosedDays = 7;

    /// <summary>현재 "overdue"만 지원. null/그 외 값은 필터링하지 않음.</summary>
    public string? SlaState { get; set; }

    public string? Search { get; set; }

    /// <summary>"none" | "status" | "system" | "category" | "assignee". 대소문자 무관, 기본 "none"(모르는 값도 none).</summary>
    public string GroupBy { get; set; } = "none";

    /// <summary>"updatedAt" | "createdAt" | "status" | "ticketNumber". 기본 "updatedAt"(모르는 값도).</summary>
    public string SortBy { get; set; } = "updatedAt";

    /// <summary>"asc" | "desc". 기본 "desc".</summary>
    public string SortDir { get; set; } = "desc";

    /// <summary>Group by가 없을 때만 쓴다(페이지 번호 방식).</summary>
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>Group by가 있을 때 그룹마다 처음 보여줄 건수(기본 10). 이때 Page/PageSize는 무시.</summary>
    public int GroupSize { get; set; } = BoardGrouping.DefaultGroupSize;

    /// <summary>"더 보기"로 펼친 그룹의 건수(그룹 key → 건수). 쿼리스트링은 "Received:30,InProgress:50".</summary>
    public Dictionary<string, int> GroupLimits { get; set; } = new();
}
