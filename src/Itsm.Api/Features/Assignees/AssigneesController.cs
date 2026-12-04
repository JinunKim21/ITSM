using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Assignees;

[Route("api/tickets")]
public class AssigneesController : ApiControllerBase
{
    private readonly IAssigneeService _assignees;

    public AssigneesController(IAssigneeService assignees)
    {
        _assignees = assignees;
    }

    // POST /api/tickets/{id}/assignees
    [HttpPost("{id:int}/assignees")]
    public async Task<ActionResult<TicketDetailDto>> AddAssignee(int id, [FromBody] AddAssigneeRequest request, CancellationToken ct)
        => OkOrError(await _assignees.AddAssigneeAsync(id, request, ct));

    // DELETE /api/tickets/{id}/assignees/{userId}
    [HttpDelete("{id:int}/assignees/{userId:int}")]
    public async Task<ActionResult<TicketDetailDto>> RemoveAssignee(int id, int userId, CancellationToken ct)
        => OkOrError(await _assignees.RemoveAssigneeAsync(id, userId, ct));
}
