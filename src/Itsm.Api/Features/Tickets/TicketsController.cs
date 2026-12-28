using Itsm.Api.Features.Notifications;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Tickets;

[Route("api/tickets")]
public class TicketsController : ApiControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly ITicketNotificationService _notifications;

    public TicketsController(ITicketService ticketService, ITicketNotificationService notifications)
    {
        _ticketService = ticketService;
        _notifications = notifications;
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

        // 알림 메일은 대기열에 넣기만 한다(발송은 백그라운드). 실패해도 티켓 생성은 성공으로 응답.
        // 티켓은 이미 저장됐으므로 사용자가 창을 닫아도(ct 취소) 메일은 만든다.
        await _notifications.TicketCreatedAsync(result.Value!.Id, me.Id, CancellationToken.None);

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

        var result = await _ticketService.UpdateTicketAsync(id, me.Id, request, expectedVersion, ct);
        // 저장 1번 = 한 사람에게 메일 1통(담당자 지정·해결·재오픈). 저장 뒤이므로 ct를 넘기지 않는다.
        if (result.Changes != null)
            await _notifications.TicketChangedAsync(id, me.Id, result.Changes, CancellationToken.None);
        return OkOrError(result);
    }
}
