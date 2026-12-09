using Itsm.Api.Data;
using Itsm.Api.Features.Tickets;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Shared;

/// <summary>
/// 티켓 버전 충돌을 409 <c>{ code: "VersionConflict", message, current }</c>로 바꾼다. 두 경우를 같은 응답으로 다룬다.
/// <list type="bullet">
/// <item><see cref="VersionConflictException"/>: If-Match로 받은 버전이 이미 낡음(사용자가 오래된 화면을 보고 수정).</item>
/// <item><see cref="DbUpdateConcurrencyException"/>: 읽은 뒤 저장하기 전에 다른 요청이 같은 티켓을 바꿈(서버 안 경합).</item>
/// </list>
/// <c>current</c>는 최신 티켓 상세(라우트에 티켓 id가 있을 때만)라서, 프론트가 다시 조회하지 않고 무엇이 바뀌었는지 보여줄 수 있다.
/// 서비스마다 catch하지 않고 여기 한 곳에서 처리한다. 예외가 올라오는 동안 서비스의 트랜잭션(<c>await using</c>)은
/// 롤백되고, SaveChanges 한 번의 변경은 원래 원자적이라 일부만 저장되는 일은 없다.
///
/// 같은 409라도 "담당자를 참조자로 추가" 같은 업무 규칙 위반(ServiceErrorType.Conflict)은 code 없이
/// <c>{ message }</c>만 내려가므로, 프론트는 code로 둘을 구분한다.
/// </summary>
public sealed class ConcurrencyConflictFilter : IAsyncExceptionFilter
{
    public const string Code = "VersionConflict";

    private readonly ILogger<ConcurrencyConflictFilter> _logger;

    public ConcurrencyConflictFilter(ILogger<ConcurrencyConflictFilter> logger)
    {
        _logger = logger;
    }

    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is not (DbUpdateConcurrencyException or VersionConflictException)) return;

        var http = context.HttpContext;
        _logger.LogInformation("동시 수정 충돌({Kind}): {Method} {Path}",
            context.Exception.GetType().Name, http.Request.Method, http.Request.Path);

        TicketDetailDto? current = null;
        if (context.RouteData.Values.TryGetValue("id", out var rawId) && int.TryParse(rawId?.ToString(), out var ticketId))
        {
            // 실패한 저장의 엔티티(낡은 값)가 추적 중이라, 비우지 않으면 상세 조회가 그 낡은 인스턴스를 돌려준다.
            http.RequestServices?.GetService<AppDbContext>()?.ChangeTracker.Clear();
            var tickets = http.RequestServices?.GetService<ITicketService>();
            if (tickets != null)
                current = await tickets.GetTicketDetailAsync(ticketId, http.RequestAborted);
        }

        if (current != null)
            http.Response.Headers.ETag = TicketVersion.ToETag(current.Version);

        context.Result = new ConflictObjectResult(new
        {
            code = Code,
            message = "다른 사용자가 먼저 이 티켓을 수정했습니다. 최신 내용을 확인한 뒤 다시 시도해 주세요.",
            current
        });
        context.ExceptionHandled = true;
    }
}
