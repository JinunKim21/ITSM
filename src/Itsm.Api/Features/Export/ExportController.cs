using Itsm.Api.Features.Board;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Export;

[Route("api/tickets/export")]
public class ExportController : ApiControllerBase
{
    private readonly ITicketExportService _export;

    public ExportController(ITicketExportService export) => _export = export;

    /// <summary>
    /// GET /api/tickets/export?format=xlsx|csv&amp;(게시판과 같은 필터·검색·정렬 파라미터)
    /// — 게시판에서 지금 보이는 조건 그대로, 페이지·"더 보기" 제한 없이 전부(종료 7일 규칙도 화면과 같음).
    /// ids=1,2,3이 있으면 그 티켓들만(게시판에서 선택한 티켓) — 이때 필터는 무시하고 정렬만 따른다.
    /// Power BI 연동은 하지 않기로 했다(2026-12-22 — 내보낸 파일을 Power BI로 가져와 쓴다).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExportTickets(
        [FromQuery] TicketListQueryParams parameters,
        [FromQuery] string format = "xlsx",
        [FromQuery] string? ids = null,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<ExportFormat>(format, ignoreCase: true, out var exportFormat) || !Enum.IsDefined(exportFormat))
            return BadRequest(new { message = Messages.InvalidExportFormat(format) });

        if (!parameters.TryBuild(out var query, out var error))
            return BadRequest(new { message = error });
        if (!TicketListQueryParams.TryParseIntList(ids, "ids", out var idList, out error))
            return BadRequest(new { message = error });

        if (idList is { Count: > 0 })
        {
            query = new TicketListQuery
            {
                Ids = idList,
                IncludeAllClosed = true,
                SortBy = query.SortBy,
                SortDir = query.SortDir
            };
        }

        var me = await GetCurrentUserAsync(ct);
        var file = await _export.ExportAsync(query, exportFormat, me, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
