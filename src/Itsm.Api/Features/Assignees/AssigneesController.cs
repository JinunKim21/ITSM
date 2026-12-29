using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Assignees;

[Route("api/tickets")]
public class AssigneesController : ApiControllerBase
{
    private readonly IAssigneeService _assignees;
    private readonly ITicketNotificationService _notifications;

    public AssigneesController(IAssigneeService assignees, ITicketNotificationService notifications)
    {
        _assignees = assignees;
        _notifications = notifications;
    }

    // POST /api/tickets/{id}/assignees
    [HttpPost("{id:int}/assignees")]
    public async Task<ActionResult<TicketDetailDto>> AddAssignee(int id, [FromBody] AddAssigneeRequest request, CancellationToken ct)
    {
        // 지정한 사람 = 변경 이력과 메일에 적힐 이름. 자기 자신을 지정했으면 메일을 보내지 않는다.
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _assignees.AddAssigneeAsync(id, me.Id, request, ct);
        if (result.Changes != null)
            await _notifications.TicketChangedAsync(id, me.Id, result.Changes, CancellationToken.None);
        return OkOrError(result);
    }
}
