using Itsm.Api.Shared.Localization;
using Itsm.Api.Domain;
using Itsm.Api.Shared.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Shared;

/// <summary>기능별 컨트롤러 공통 베이스. ServiceResult 실패를 400/404/409 응답으로 바꾼다.</summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult ToErrorResult(ServiceErrorType type, string error) => type switch
    {
        ServiceErrorType.NotFound => NotFound(new { message = error }),
        ServiceErrorType.Conflict => Conflict(new { message = error }),
        ServiceErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = error }),
        ServiceErrorType.Unavailable => StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = error }),
        _ => BadRequest(new { message = error })
    };

    /// <summary>
    /// 현재 로그인 사용자(ICurrentUser). "누가 했는지"(요청자·행위자·작성자·소유자)는 요청 바디가 아니라 여기서 얻는다.
    /// null이면 UnauthorizedUser()를 반환할 것.
    /// </summary>
    protected Task<User?> GetCurrentUserAsync(CancellationToken ct) =>
        HttpContext.RequestServices.GetRequiredService<ICurrentUser>().GetAsync(ct);

    protected ActionResult UnauthorizedUser() =>
        Unauthorized(new { message = Messages.LoginRequired });

    /// <summary>성공이면 200 + 값, 실패면 ToErrorResult.</summary>
    protected ActionResult<T> OkOrError<T>(ServiceResult<T> result) =>
        result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);

    /// <summary>
    /// If-Match 헤더(클라이언트가 보고 있던 티켓 버전)를 읽는다. 헤더가 없으면 expected=null(검사 안 함).
    /// false면 형식 오류 → InvalidIfMatch()를 반환할 것.
    /// </summary>
    protected bool TryReadIfMatch(out byte[]? expected) =>
        TicketVersion.TryParseIfMatch(Request.Headers.IfMatch.ToString(), out expected);

    protected ActionResult InvalidIfMatch() =>
        BadRequest(new { message = Messages.InvalidIfMatch });
}
