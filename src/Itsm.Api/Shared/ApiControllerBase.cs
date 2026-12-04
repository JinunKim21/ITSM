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

    /// <summary>성공이면 200 + 값, 실패면 ToErrorResult.</summary>
    protected ActionResult<T> OkOrError<T>(ServiceResult<T> result) =>
        result.Succeeded ? Ok(result.Value) : ToErrorResult(result.ErrorType, result.Error!);
}
