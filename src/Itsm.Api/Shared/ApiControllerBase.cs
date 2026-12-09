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
        _ => BadRequest(new { message = error })
    };

    /// <summary>
    /// 현재 로그인 사용자(ICurrentUser). "누가 했는지"(요청자·행위자·작성자·소유자)는 요청 바디가 아니라 여기서 얻는다.
    /// null이면 UnauthorizedUser()를 반환할 것.
    /// </summary>
    protected Task<User?> GetCurrentUserAsync(CancellationToken ct) =>
        HttpContext.RequestServices.GetRequiredService<ICurrentUser>().GetAsync(ct);

    protected ActionResult UnauthorizedUser() =>
        Unauthorized(new { message = "로그인 사용자를 확인할 수 없습니다." });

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
        BadRequest(new { message = "If-Match 헤더 형식이 올바르지 않습니다. 티켓 응답의 version 값을 그대로 보내 주세요." });

    /// <summary>응답에 ETag(티켓 버전)를 붙인다.</summary>
    protected void SetETag(string version) => Response.Headers.ETag = TicketVersion.ToETag(version);

    /// <summary>OkOrError와 같되, 성공하면 새 버전을 ETag로도 붙인다.</summary>
    protected ActionResult<T> OkOrErrorWithETag<T>(ServiceResult<T> result, Func<T, string> version)
    {
        if (result.Succeeded) SetETag(version(result.Value!));
        return OkOrError(result);
    }
}
