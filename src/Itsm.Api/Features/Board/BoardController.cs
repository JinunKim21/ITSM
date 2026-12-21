using Itsm.Api.Shared.Localization;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Board;

[Route("api/tickets")]
public class BoardController : ApiControllerBase
{
    private readonly IBoardService _boardService;

    public BoardController(IBoardService boardService)
    {
        _boardService = boardService;
    }

    // GET /api/tickets
    [HttpGet]
    public async Task<ActionResult<TicketListResponse>> GetTickets(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? systemId,
        [FromQuery] string? categoryId,
        [FromQuery] int? assigneeId,
        [FromQuery] int? observerId,
        [FromQuery] bool? pingPongOnly,
        [FromQuery] string? slaState,
        [FromQuery] string? search,
        [FromQuery] string? groupBy,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] int groupSize = BoardGrouping.DefaultGroupSize,
        [FromQuery] string? groupLimits = null,
        CancellationToken ct = default)
    {
        if (!TryParseEnumList<TicketStatus>(status, out var statusList, out var statusError))
            return BadRequest(statusError);
        if (!TryParseEnumList<TicketPriority>(priority, out var priorityList, out var priorityError))
            return BadRequest(priorityError);
        if (!TryParseIntList(systemId, "systemId", out var systemIds, out var systemError))
            return BadRequest(systemError);
        if (!TryParseIntList(categoryId, "categoryId", out var categoryIds, out var categoryError))
            return BadRequest(categoryError);
        if (!BoardGrouping.TryParseLimits(groupLimits, out var limits))
            return BadRequest(new { message = Messages.InvalidGroupLimits });

        var query = new TicketListQuery
        {
            Status = statusList,
            Priority = priorityList,
            SystemIds = systemIds,
            CategoryIds = categoryIds,
            AssigneeId = assigneeId,
            ObserverId = observerId,
            PingPongOnly = pingPongOnly,
            SlaState = slaState,
            Search = search,
            GroupBy = groupBy ?? "none",
            SortBy = sortBy ?? "updatedAt",
            SortDir = sortDir ?? "desc",
            Page = page,
            PageSize = pageSize,
            GroupSize = groupSize,
            GroupLimits = limits
        };

        var result = await _boardService.GetTicketListAsync(query, ct);
        return Ok(result);
    }

    /// <summary>"3,5" 형태의 콤마 구분 id 목록(시스템·카테고리 필터).</summary>
    private static bool TryParseIntList(string? raw, string name, out List<int>? result, out string? error)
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
