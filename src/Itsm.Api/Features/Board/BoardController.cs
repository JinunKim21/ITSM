using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Board;

[Route("api/tickets")]
public class BoardController : ApiControllerBase
{
    private readonly IBoardService _boardService;

    public BoardController(IBoardService boardService)
    {
        _boardService = boardService;
    }

    // GET /api/tickets — 쿼리 파라미터는 TicketListQueryParams 참고(내보내기와 공용).
    [HttpGet]
    public async Task<ActionResult<TicketListResponse>> GetTickets(
        [FromQuery] TicketListQueryParams parameters,
        CancellationToken ct = default)
    {
        if (!parameters.TryBuild(out var query, out var error))
            return BadRequest(new { message = error });

        var result = await _boardService.GetTicketListAsync(query, ct);
        return Ok(result);
    }
}
