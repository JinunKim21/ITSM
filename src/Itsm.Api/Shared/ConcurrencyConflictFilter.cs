using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Shared;

/// <summary>
/// 티켓 동시 수정 충돌을 409 <c>{ code: "VersionConflict", message }</c>로 바꾼다. 두 경우를 같은 응답으로 다룬다.
/// <list type="bullet">
/// <item><see cref="VersionConflictException"/>: If-Match로 받은 버전이 이미 낡음(사용자가 보는 동안 다른 사람이 수정).</item>
/// <item><see cref="DbUpdateConcurrencyException"/>: 읽은 뒤 저장하기 전에 다른 요청이 같은 티켓을 바꿈(드문 경합).</item>
/// </list>
/// 프론트는 "다른 사용자가 먼저 수정했다"는 안내만 띄우고 상세를 다시 불러온다.
/// 같은 409라도 업무 규칙 위반(ServiceErrorType.Conflict)은 code 없이 <c>{ message }</c>라 code로 구분한다.
/// </summary>
public sealed class ConcurrencyConflictFilter : IExceptionFilter
{
    public const string Code = "VersionConflict";

    private readonly ILogger<ConcurrencyConflictFilter> _logger;

    public ConcurrencyConflictFilter(ILogger<ConcurrencyConflictFilter> logger)
    {
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not (DbUpdateConcurrencyException or VersionConflictException)) return;

        var http = context.HttpContext;
        _logger.LogInformation("동시 수정 충돌({Kind}): {Method} {Path}",
            context.Exception.GetType().Name, http.Request.Method, http.Request.Path);

        context.Result = new ConflictObjectResult(new
        {
            code = Code,
            message = Messages.VersionConflict
        });
        context.ExceptionHandled = true;
    }
}
