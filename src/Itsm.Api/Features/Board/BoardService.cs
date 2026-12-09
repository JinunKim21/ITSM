using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Board;

/// <summary>게시판 목록 조회: 필터 → 정렬 → 페이징 → 페이지 내 그룹핑.</summary>
public interface IBoardService
{
    Task<TicketListResponse> GetTicketListAsync(TicketListQuery query, CancellationToken ct = default);
}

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
        var ticketsQuery = _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .AsQueryable();

        if (query.Status is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Status.Contains(t.Status));
        if (query.Priority is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Priority.Contains(t.Priority));
        if (query.Type is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Type.Contains(t.Type));
        if (query.AssigneeId is int assigneeId)
            ticketsQuery = ticketsQuery.Where(t => t.Assignees.Any(a => a.UserId == assigneeId));
        if (query.ObserverId is int observerId)
            ticketsQuery = ticketsQuery.Where(t => t.Observers.Any(o => o.UserId == observerId));
        if (query.PingPongOnly == true)
            ticketsQuery = ticketsQuery.Where(t => t.PingPongReason != null);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            ticketsQuery = ticketsQuery.Where(t => t.Title.Contains(search) || t.TicketNumber.Contains(search));
        }

        var tickets = await ticketsQuery.ToListAsync(ct);

        // 이 시스템 규모(상담원 ~100명, 티켓 수 적음)에서는 정지시간/SLA 계산을 매번 인메모리로
        // 해도 성능 문제가 되지 않는다 (CLAUDE.md 참고). DB에 컬럼 캐싱하지 않는다.
        var now = DateTime.UtcNow;
        var pausedByTicket = await _sla.GetPausedDurationsAsync(tickets.Select(t => t.Id).ToList(), now, ct);
        var slaPolicies = await _sla.GetPolicyLookupAsync(ct);

        var items = tickets
            .Select(t => MapToListItem(t, pausedByTicket.GetValueOrDefault(t.Id), slaPolicies))
            .ToList();

        if (string.Equals(query.SlaState, "overdue", StringComparison.OrdinalIgnoreCase))
            items = items.Where(i => i.IsOverdue).ToList();

        items = SortItems(items, query.SortBy, query.SortDir);

        var totalCount = items.Count;

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize < 1 ? 50 : Math.Min(query.PageSize, 500);

        // 참고(설계 판단): 페이징은 그룹핑 이전의 "필터+정렬된 전체 목록"에 적용하고,
        // 그룹핑은 그 페이지 안에서만 이뤄진다. 그룹별로 전체를 다 보여주는 무한 그룹 UI가
        // 아니라, 게시판형 페이지 단위 목록이 기본 요구사항이기 때문. (CLAUDE.md 결정 기록 참고)
        var paged = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        var groups = GroupItems(paged, query.GroupBy);

        return new TicketListResponse { Groups = groups, TotalCount = totalCount };
    }

    private static TicketListItemDto MapToListItem(Ticket t, TimeSpan pausedDuration, Dictionary<(TicketType, TicketPriority), SlaPolicy> slaPolicies)
    {
        var primary = t.Assignees.FirstOrDefault(a => a.IsPrimary);

        return new TicketListItemDto
        {
            Id = t.Id,
            TicketNumber = t.TicketNumber,
            Title = t.Title,
            Type = t.Type,
            Priority = t.Priority,
            Status = t.Status,
            PingPongReason = t.PingPongReason,
            RequesterId = t.RequesterId,
            RequesterName = t.Requester.Name,
            PrimaryAssignee = primary == null ? null : AssigneeDto.From(primary),
            AssigneeCount = t.Assignees.Count,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            ResolvedAt = t.ResolvedAt,
            Version = TicketVersion.Format(t.RowVersion),
            IsSlaPaused = t.PingPongReason != null,
            IsOverdue = SlaCalculator.ComputeIsOverdue(t, pausedDuration, slaPolicies)
        };
    }

    private static List<TicketListItemDto> SortItems(List<TicketListItemDto> items, string sortBy, string sortDir)
    {
        var desc = !string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        IOrderedEnumerable<TicketListItemDto> ordered = sortBy?.ToLowerInvariant() switch
        {
            "createdat" => desc ? items.OrderByDescending(i => i.CreatedAt) : items.OrderBy(i => i.CreatedAt),
            "priority" => desc ? items.OrderByDescending(i => i.Priority) : items.OrderBy(i => i.Priority),
            "status" => desc ? items.OrderByDescending(i => i.Status) : items.OrderBy(i => i.Status),
            "ticketnumber" => desc ? items.OrderByDescending(i => i.TicketNumber) : items.OrderBy(i => i.TicketNumber),
            _ => desc ? items.OrderByDescending(i => i.UpdatedAt) : items.OrderBy(i => i.UpdatedAt),
        };

        return ordered.ToList();
    }

    private static List<TicketGroupDto> GroupItems(List<TicketListItemDto> items, string groupBy)
    {
        switch (groupBy?.ToLowerInvariant())
        {
            case "status":
                return items.GroupBy(i => i.Status)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = EnumLabels.Status[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "priority":
                return items.GroupBy(i => i.Priority)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = EnumLabels.Priority[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "type":
                return items.GroupBy(i => i.Type)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = EnumLabels.Type[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "assignee":
                return items.GroupBy(i => i.PrimaryAssignee?.UserId ?? 0)
                    .Select(g => new TicketGroupDto
                    {
                        Key = g.Key == 0 ? "unassigned" : g.Key.ToString(),
                        Label = g.Key == 0 ? "미배정" : g.First().PrimaryAssignee!.Name,
                        Count = g.Count(),
                        Items = g.ToList()
                    })
                    .ToList();

            default:
                return [new TicketGroupDto { Key = "all", Label = "전체", Count = items.Count, Items = items }];
        }
    }
}
