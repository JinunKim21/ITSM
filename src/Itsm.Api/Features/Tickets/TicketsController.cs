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
        => OkOrError(await _ticketService.UpdateTicketAsync(id, request, ct));
}
