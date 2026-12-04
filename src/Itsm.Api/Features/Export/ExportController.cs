using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Export;

[Route("api/tickets/export")]
public class ExportController : ApiControllerBase
{
    // GET /api/tickets/export?format=xlsx|csv
    // TODO(범위 밖): 실제 Excel/CSV 생성 로직은 이번 스캐폴딩에서 구현하지 않는다.
    // ClosedXML/EPPlus 등으로 BoardService.GetTicketListAsync 결과를 파일로 직렬화하는 작업이 남아있다.
    [HttpGet]
    public IActionResult ExportTickets([FromQuery] string format = "xlsx")
    {
        return StatusCode(StatusCodes.Status501NotImplemented, new
        {
            message = $"'{format}' 내보내기는 아직 구현되지 않았습니다. (TODO: Excel/CSV 생성 로직)"
        });
    }

    // GET /api/tickets/export/powerbi
    // TODO(범위 밖): Power BI 데이터셋 연동(OData 피드 또는 REST push API)은 이번 스캐폴딩에서 구현하지 않는다.
    [HttpGet("powerbi")]
    public IActionResult ExportPowerBi()
    {
        return StatusCode(StatusCodes.Status501NotImplemented, new
        {
            message = "Power BI 연동은 아직 구현되지 않았습니다. (TODO: OData 피드/REST push API)"
        });
    }
}
