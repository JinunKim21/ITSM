using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.StatusWorkflow;

[Route("api/tickets")]
public class StatusController : ApiControllerBase
{
    private readonly IStatusWorkflowService _statusWorkflow;

    public StatusController(IStatusWorkflowService statusWorkflow)
    {
        _statusWorkflow = statusWorkflow;
    }

    // PATCH /api/tickets/{id}/status
    // If-Match: 보고 있던 티켓 버전(선택). 있으면 그 사이 다른 사람이 바꿨을 때 409 VersionConflict.
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TicketDetailDto>> UpdateStatus(int id, [FromBody] UpdateTicketStatusRequest request, CancellationToken ct)
    {
        if (!TryReadIfMatch(out var expectedVersion)) return InvalidIfMatch();

        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        return OkOrErrorWithETag(await _statusWorkflow.UpdateStatusAsync(id, me.Id, request, expectedVersion, ct), d => d.Version);
    }
}
