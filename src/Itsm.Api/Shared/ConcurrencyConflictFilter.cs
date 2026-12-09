using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Shared;

/// <summary>
/// 저장 중 낙관적 동시성 충돌(DbUpdateConcurrencyException)을 409 + <c>code: "VersionConflict"</c>로 바꾼다.
/// 서비스마다 SaveChanges를 try/catch하지 않고 여기 한 곳에서 처리한다. 예외가 올라오는 동안 서비스의
/// 트랜잭션(<c>await using</c>)은 롤백되고, SaveChanges 한 번의 변경은 원래 원자적이라 일부만 저장되는 일은 없다.
///
/// 같은 409라도 "담당자를 참조자로 추가" 같은 업무 규칙 위반(ServiceErrorType.Conflict)은 code 없이
/// <c>{ message }</c>만 내려가므로, 프론트는 code로 둘을 구분한다.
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
        if (context.Exception is not DbUpdateConcurrencyException) return;

        _logger.LogInformation("동시 수정 충돌: {Method} {Path}",
            context.HttpContext.Request.Method, context.HttpContext.Request.Path);

        context.Result = new ConflictObjectResult(new
        {
            code = Code,
            message = "다른 사용자가 먼저 이 티켓을 수정했습니다. 새로고침한 뒤 다시 시도해 주세요."
        });
        context.ExceptionHandled = true;
    }
}
