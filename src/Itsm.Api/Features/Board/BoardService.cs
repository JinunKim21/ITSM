using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Board;

/// <summary>게시판 목록 조회: 필터 → 정렬 → (그룹 없으면) 페이징 / (그룹 있으면) 그룹별 앞 N건.</summary>
public interface IBoardService
{
    Task<TicketListResponse> GetTicketListAsync(TicketListQuery query, CancellationToken ct = default);

    /// <summary>
    /// 필터 → 정렬까지만 한 전체 목록(페이징·그룹 없음). 게시판 목록과 내보내기(Features/Export)가 같은 조건·순서를 쓰도록 공용.
    /// 티켓 엔티티(요청자·시스템·카테고리·담당자 포함, 추적 안 함)를 함께 돌려줘서 목록 DTO에 없는 값도 쓸 수 있다.
    /// </summary>
    Task<List<BoardRow>> GetRowsAsync(TicketListQuery query, CancellationToken ct = default);
}

/// <summary>목록 한 줄 — 티켓 엔티티와 그 목록 DTO(SLA 초과 계산 포함).</summary>
public sealed record BoardRow(Ticket Ticket, TicketListItemDto Item);

public class BoardService : IBoardService
{
    private readonly AppDbContext _db;
    private readonly ISlaCalculator _sla;

    public BoardService(AppDbContext db, ISlaCalculator sla)
    {
        _db = db;
        _sla = sla;
    }

    public async Task<TicketListResponse> GetTicketListAsync(TicketListQuery query, CancellationToken ct = default)
    {
        var items = (await GetRowsAsync(query, ct)).Select(r => r.Item).ToList();
        var totalCount = items.Count;

        // Group by가 있으면 페이지 번호 대신 그룹마다 앞에서부터 GroupSize건(펼친 그룹은 GroupLimits 건수)을 준다.
        // 그룹 건수는 전체 기준 — 큰 그룹 하나가 1페이지를 다 차지해 다른 그룹이 안 보이는 일을 막는다(BoardGrouping 참고).
        if (BoardGrouping.IsGrouped(query.GroupBy))
        {
            var groups = BoardGrouping.Build(items, query.GroupBy, query.GroupSize, query.GroupLimits);
            return new TicketListResponse { Groups = groups, TotalCount = totalCount };
        }

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize < 1 ? 50 : Math.Min(query.PageSize, 500);
        var paged = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new TicketListResponse
        {
            Groups = [new TicketGroupDto { Key = "all", Label = "전체", Count = paged.Count, Items = paged }],
            TotalCount = totalCount
        };
    }

    public async Task<List<BoardRow>> GetRowsAsync(TicketListQuery query, CancellationToken ct = default)
    {
        var ticketsQuery = _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .Include(t => t.System)
            .Include(t => t.Category)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .AsQueryable();

        if (query.Ids is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Ids.Contains(t.Id));
        if (query.Status is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Status.Contains(t.Status));
        if (query.SystemIds is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.SystemIds.Contains(t.SystemId));
        if (query.CategoryIds is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.CategoryIds.Contains(t.CategoryId));
        if (query.AssigneeId is int assigneeId)
            ticketsQuery = ticketsQuery.Where(t => t.Assignees.Any(a => a.UserId == assigneeId));
        if (query.RequesterId is int requesterId)
            ticketsQuery = ticketsQuery.Where(t => t.RequesterId == requesterId);
        if (query.ObserverId is int observerId)
            ticketsQuery = ticketsQuery.Where(t => t.Observers.Any(o => o.UserId == observerId));
        if (query.PingPongOnly == true)
            ticketsQuery = ticketsQuery.Where(t => t.PingPongReason != null);
        if (!query.IncludeAllClosed && string.IsNullOrWhiteSpace(query.Search))
        {
            // 오래된 종료 티켓은 기본 조회에서 뺀다(전부 보려면 includeAllClosed=true — 게시판 "종료"·"내 요청" 탭).
            // 검색어가 있으면 빼지 않는다 — 예전 티켓을 번호·제목으로 찾을 수 있게. 검색 조건이 SQL에서 먼저 걸러서
            // 맞는 티켓만 읽으므로 부하는 거의 늘지 않는다.
            // ClosedAt이 비어 있는 종료 티켓(예전 데이터)은 UpdatedAt으로 판단한다.
            var closedSince = DateTime.UtcNow.AddDays(-TicketListQuery.RecentClosedDays);
            ticketsQuery = ticketsQuery.Where(t =>
                t.Status != TicketStatus.Closed || (t.ClosedAt ?? t.UpdatedAt) >= closedSince);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            ticketsQuery = ticketsQuery.Where(t => t.Title.Contains(search) || t.TicketNumber.Contains(search));
        }

        var tickets = await ticketsQuery.ToListAsync(ct);

        // 이 시스템 규모(상담원 ~100명, 티켓 수 적음)에서는 정지시간/SLA 계산을 매번 인메모리로
        // 해도 성능 문제가 되지 않는다 (CLAUDE.md 참고). DB에 컬럼 캐싱하지 않는다.
        var now = DateTime.UtcNow;
        var calendar = await _sla.GetCalendarAsync(ct);
        var pausedByTicket = await _sla.GetPausedDurationsAsync(tickets.Select(t => t.Id).ToList(), now, calendar, ct);
        var slaPolicies = await _sla.GetPolicyLookupAsync(ct);

        var rows = tickets
            .Select(t => new BoardRow(t, MapToListItem(t, pausedByTicket.GetValueOrDefault(t.Id), slaPolicies, calendar)))
            .ToList();

        if (string.Equals(query.SlaState, "overdue", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(r => r.Item.IsOverdue).ToList();

        return SortRows(rows, query.SortBy, query.SortDir);
    }

    private static TicketListItemDto MapToListItem(Ticket t, TimeSpan pausedDuration, Dictionary<int, SlaPolicy> slaPolicies, WorkingCalendar calendar)
    {
        var primary = t.Assignees.FirstOrDefault(a => a.IsPrimary);

        return new TicketListItemDto
        {
            Id = t.Id,
            TicketNumber = t.TicketNumber,
            Title = t.Title,
            SystemId = t.SystemId,
            SystemName = t.System.Name,
            SystemSortOrder = t.System.SortOrder,
            CategoryId = t.CategoryId,
            CategoryName = t.Category.Name,
            CategorySortOrder = t.Category.SortOrder,
            Status = t.Status,
            PingPongReason = t.PingPongReason,
            RequesterId = t.RequesterId,
            RequesterName = t.Requester.Name,
            PrimaryAssignee = primary == null ? null : AssigneeDto.From(primary),
            AssigneeCount = t.Assignees.Count,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            ResolvedAt = t.ResolvedAt,
            IsSlaPaused = t.PingPongReason != null,
            IsOverdue = SlaCalculator.ComputeIsOverdue(t, pausedDuration, slaPolicies, calendar)
        };
    }


    private static List<BoardRow> SortRows(List<BoardRow> rows, string sortBy, string sortDir)
    {
        var desc = !string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        IOrderedEnumerable<BoardRow> ordered = sortBy?.ToLowerInvariant() switch
        {
            "createdat" => desc ? rows.OrderByDescending(r => r.Item.CreatedAt) : rows.OrderBy(r => r.Item.CreatedAt),
            "status" => desc ? rows.OrderByDescending(r => r.Item.Status) : rows.OrderBy(r => r.Item.Status),
            "ticketnumber" => desc ? rows.OrderByDescending(r => r.Item.TicketNumber) : rows.OrderBy(r => r.Item.TicketNumber),
            _ => desc ? rows.OrderByDescending(r => r.Item.UpdatedAt) : rows.OrderBy(r => r.Item.UpdatedAt),
        };

        // 같은 값끼리는 Id(최신 먼저)로 고정 — 폴링·"더 보기" 사이에 행 순서가 바뀌거나 중복·누락되지 않게.
        return ordered.ThenByDescending(r => r.Item.Id).ToList();
    }
}
