using Itsm.Api.Contracts;
using Itsm.Api.Domain;
using Itsm.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public class TicketsController : ControllerBase
{
    private readonly ITicketService _ticketService;

    public TicketsController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    // GET /api/tickets
    [HttpGet]
    public async Task<ActionResult<TicketListResponse>> GetTickets(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? type,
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
        CancellationToken ct = default)
    {
        if (!TryParseEnumList<TicketStatus>(status, out var statusList, out var statusError))
            return BadRequest(statusError);
        if (!TryParseEnumList<TicketPriority>(priority, out var priorityList, out var priorityError))
            return BadRequest(priorityError);
        if (!TryParseEnumList<TicketType>(type, out var typeList, out var typeError))
            return BadRequest(typeError);

        var query = new TicketListQuery
        {
            Status = statusList,
            Priority = priorityList,
            Type = typeList,
            AssigneeId = assigneeId,
            ObserverId = observerId,
            PingPongOnly = pingPongOnly,
            SlaState = slaState,
            Search = search,
            GroupBy = groupBy ?? "none",
            SortBy = sortBy ?? "updatedAt",
            SortDir = sortDir ?? "desc",
            Page = page,
            PageSize = pageSize
        };

        var result = await _ticketService.GetTicketListAsync(query, ct);
        return Ok(result);
    }

    // GET /api/tickets/{id}
    [HttpGet("{id:int}")]
    public async Task<ActionResult<TicketDetailDto>> GetTicket(int id, CancellationToken ct)
    {
        var detail = await _ticketService.GetTicketDetailAsync(id, ct);
        return detail == null ? NotFound() : Ok(detail);
    }

    // POST /api/tickets
    [HttpPost]
    public async Task<ActionResult<TicketDetailDto>> CreateTicket([FromBody] CreateTicketRequest request, CancellationToken ct)
    {
        var result = await _ticketService.CreateTicketAsync(request, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        return CreatedAtAction(nameof(GetTicket), new { id = result.Value!.Id }, result.Value);
    }

    // PATCH /api/tickets/{id}
    [HttpPatch("{id:int}")]
    public async Task<ActionResult<TicketDetailDto>> UpdateTicket(int id, [FromBody] UpdateTicketRequest request, CancellationToken ct)
    {
        var result = await _ticketService.UpdateTicketAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // PATCH /api/tickets/{id}/status
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TicketDetailDto>> UpdateStatus(int id, [FromBody] UpdateTicketStatusRequest request, CancellationToken ct)
    {
        var result = await _ticketService.UpdateStatusAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // POST /api/tickets/{id}/assignees
    [HttpPost("{id:int}/assignees")]
    public async Task<ActionResult<TicketDetailDto>> AddAssignee(int id, [FromBody] AddAssigneeRequest request, CancellationToken ct)
    {
        var result = await _ticketService.AddAssigneeAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // DELETE /api/tickets/{id}/assignees/{userId}
    [HttpDelete("{id:int}/assignees/{userId:int}")]
    public async Task<ActionResult<TicketDetailDto>> RemoveAssignee(int id, int userId, CancellationToken ct)
    {
        var result = await _ticketService.RemoveAssigneeAsync(id, userId, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // POST /api/tickets/{id}/observers
    [HttpPost("{id:int}/observers")]
    public async Task<ActionResult<TicketDetailDto>> AddObserver(int id, [FromBody] AddObserverRequest request, CancellationToken ct)
    {
        var result = await _ticketService.AddObserverAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // DELETE /api/tickets/{id}/observers/{userId}
    [HttpDelete("{id:int}/observers/{userId:int}")]
    public async Task<ActionResult<TicketDetailDto>> RemoveObserver(int id, int userId, CancellationToken ct)
    {
        var result = await _ticketService.RemoveObserverAsync(id, userId, ct);
        return result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
    }

    // GET /api/tickets/{id}/comments
    [HttpGet("{id:int}/comments")]
    public async Task<ActionResult<List<CommentDto>>> GetComments(int id, CancellationToken ct)
    {
        var detail = await _ticketService.GetTicketDetailAsync(id, ct);
        if (detail == null) return NotFound();

        var comments = await _ticketService.GetCommentsAsync(id, ct);
        return Ok(comments);
    }

    // POST /api/tickets/{id}/comments
    [HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(int id, [FromBody] CreateCommentRequest request, CancellationToken ct)
    {
        var result = await _ticketService.AddCommentAsync(id, request, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        return CreatedAtAction(nameof(GetComments), new { id }, result.Value);
    }

    // GET /api/tickets/export?format=xlsx|csv
    // TODO(범위 밖): 실제 Excel/CSV 생성 로직은 이번 스캐폴딩에서 구현하지 않는다.
    // ClosedXML/EPPlus 등으로 TicketService.GetTicketListAsync 결과를 파일로 직렬화하는 작업이 남아있다.
    [HttpGet("export")]
    public IActionResult ExportTickets([FromQuery] string format = "xlsx")
    {
        return StatusCode(StatusCodes.Status501NotImplemented, new
        {
            message = $"'{format}' 내보내기는 아직 구현되지 않았습니다. (TODO: Excel/CSV 생성 로직)"
        });
    }

    // GET /api/tickets/export/powerbi
    // TODO(범위 밖): Power BI 데이터셋 연동(OData 피드 또는 REST push API)은 이번 스캐폴딩에서 구현하지 않는다.
    [HttpGet("export/powerbi")]
    public IActionResult ExportPowerBi()
    {
        return StatusCode(StatusCodes.Status501NotImplemented, new
        {
            message = "Power BI 연동은 아직 구현되지 않았습니다. (TODO: OData 피드/REST push API)"
        });
    }

    // =====================================================================
    // 헬퍼
    // =====================================================================

    private ActionResult ToErrorResult(ServiceErrorType type, string error) => type switch
    {
        ServiceErrorType.NotFound => NotFound(new { message = error }),
        ServiceErrorType.Conflict => Conflict(new { message = error }),
        _ => BadRequest(new { message = error })
    };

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
                error = $"'{part}'은(는) 유효한 {typeof(TEnum).Name} 값이 아닙니다.";
                return false;
            }
            values.Add(parsed);
        }

        result = values;
        return true;
    }
}
