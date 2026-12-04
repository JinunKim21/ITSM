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
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TicketDetailDto>> UpdateStatus(int id, [FromBody] UpdateTicketStatusRequest request, CancellationToken ct)
        => OkOrError(await _statusWorkflow.UpdateStatusAsync(id, request, ct));
}
