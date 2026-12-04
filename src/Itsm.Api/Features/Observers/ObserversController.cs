using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Observers;

[Route("api/tickets")]
public class ObserversController : ApiControllerBase
{
    private readonly IObserverService _observers;

    public ObserversController(IObserverService observers)
    {
        _observers = observers;
    }

    // POST /api/tickets/{id}/observers
    [HttpPost("{id:int}/observers")]
    public async Task<ActionResult<TicketDetailDto>> AddObserver(int id, [FromBody] AddObserverRequest request, CancellationToken ct)
        => OkOrError(await _observers.AddObserverAsync(id, request, ct));

    // DELETE /api/tickets/{id}/observers/{userId}
    [HttpDelete("{id:int}/observers/{userId:int}")]
    public async Task<ActionResult<TicketDetailDto>> RemoveObserver(int id, int userId, CancellationToken ct)
        => OkOrError(await _observers.RemoveObserverAsync(id, userId, ct));
}
