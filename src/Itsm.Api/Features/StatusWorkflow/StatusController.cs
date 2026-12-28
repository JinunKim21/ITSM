using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.StatusWorkflow;

[Route("api/tickets")]
public class StatusController : ApiControllerBase
{
    private readonly IStatusWorkflowService _statusWorkflow;
    private readonly ITicketNotificationService _notifications;

    public StatusController(IStatusWorkflowService statusWorkflow, ITicketNotificationService notifications)
    {
        _statusWorkflow = statusWorkflow;
        _notifications = notifications;
    }

    // PATCH /api/tickets/{id}/status
    // If-Match: 보고 있던 티켓 버전(선택). 있으면 그 사이 다른 사람이 바꿨을 때 409 VersionConflict.
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TicketDetailDto>> UpdateStatus(int id, [FromBody] UpdateTicketStatusRequest request, CancellationToken ct)
    {
        if (!TryReadIfMatch(out var expectedVersion)) return InvalidIfMatch();

        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _statusWorkflow.UpdateStatusAsync(id, me.Id, request, expectedVersion, ct);
        if (result.Changes != null)
            await _notifications.TicketChangedAsync(id, me.Id, result.Changes, CancellationToken.None);
        return OkOrError(result);
    }
}
