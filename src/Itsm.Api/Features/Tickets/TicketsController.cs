using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Tickets;

[Route("api/tickets")]
public class TicketsController : ApiControllerBase
{
    private readonly ITicketService _ticketService;

    public TicketsController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    // GET /api/tickets/{id}
    [HttpGet("{id:int}")]
    public async Task<ActionResult<TicketDetailDto>> GetTicket(int id, CancellationToken ct)
    {
        var detail = await _ticketService.GetTicketDetailAsync(id, ct);
        if (detail == null) return NotFound();

        return Ok(detail);
    }

    // POST /api/tickets
    [HttpPost]
    public async Task<ActionResult<TicketDetailDto>> CreateTicket([FromBody] CreateTicketRequest request, CancellationToken ct)
    {
        // 등록한 사람 = 현재 로그인 사용자. 요청자는 바디의 RequesterId(대리 접수 가능).
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _ticketService.CreateTicketAsync(me.Id, request, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        return CreatedAtAction(nameof(GetTicket), new { id = result.Value!.Id }, result.Value);
    }

    // PATCH /api/tickets/{id} — 상세 모달의 "저장". 일반 필드·상태·핑퐁 사유·담당자·참조자를 한 번에(한 트랜잭션).
    // If-Match: 보고 있던 티켓 버전(선택). 있으면 그 사이 다른 사람이 바꿨을 때 409 VersionConflict.
    [HttpPatch("{id:int}")]
    public async Task<ActionResult<TicketDetailDto>> UpdateTicket(int id, [FromBody] UpdateTicketRequest request, CancellationToken ct)
    {
        if (!TryReadIfMatch(out var expectedVersion)) return InvalidIfMatch();

        // 상태 이벤트의 행위자 = 현재 로그인 사용자.
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        return OkOrError(await _ticketService.UpdateTicketAsync(id, me.Id, request, expectedVersion, ct));
    }
}
