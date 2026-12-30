using Itsm.Api.Shared;
using Itsm.Api.Shared.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.ClientErrors;

/// <param name="ErrorId">화면이 만든 오류 번호 — 사용자에게 보인 번호와 같다.</param>
/// <param name="Path">오류가 난 화면 주소(쿼리스트링 제외).</param>
public record ClientErrorRequest(string? ErrorId, string? Message, string? Stack, string? ComponentStack, string? Path);

/// <summary>
/// 브라우저 화면에서 난 오류를 서버 로그에 남긴다(DB에는 저장하지 않음).
/// 브라우저가 보낸 값이라 믿지 않는다: 길이를 자르고, 가짜 로그 줄을 만들지 못하게 줄바꿈 뒤를 들여 쓴다.
/// </summary>
[Route("api/client-errors")]
public class ClientErrorsController(ILogger<ClientErrorsController> logger) : ApiControllerBase
{
    // POST /api/client-errors
    [HttpPost]
    [RequestSizeLimit(64 * 1024)]
    public IActionResult Report([FromBody] ClientErrorRequest request)
    {
        logger.LogError("화면 오류 {ErrorId}: {Path} (사용자 {User}) {Message}\n    {Stack}\n    {ComponentStack}",
            Clean(request.ErrorId, 16), Clean(request.Path, 200), UnexpectedErrorHandler.UserLabel(HttpContext),
            Clean(request.Message, 500), Clean(request.Stack, 4000), Clean(request.ComponentStack, 2000));
        return NoContent();
    }

    private static string Clean(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return "-";
        var text = value.Trim();
        if (text.Length > max) text = text[..max] + "…";
        return text.ReplaceLineEndings("\n    ");
    }
}
