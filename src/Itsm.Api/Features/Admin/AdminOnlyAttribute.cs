using Itsm.Api.Shared.Localization;
using Itsm.Api.Shared.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Itsm.Api.Features.Admin;

/// <summary>
/// 관리자(User.IsAdmin)만 통과시키는 필터. 로그인 사용자를 못 찾으면 401, 관리자가 아니면 403.
/// [Authorize(Policy=...)]를 쓰지 않는 이유: 개발용 인증이 꺼진 환경에는 기본 인증 스킴이 없어 Challenge가 예외를 던지고,
/// 다른 API들도 ApiControllerBase.UnauthorizedUser()처럼 { message } 형태로 직접 응답하고 있어서 그 형식에 맞췄다.
/// Entra ID App Role(예: roles 클레임의 ITSM.Admin)도 관리자로 인정하려면 여기서 함께 확인하면 된다.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AdminOnlyAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        var user = await currentUser.GetAsync(context.HttpContext.RequestAborted);

        if (user == null)
        {
            context.Result = new UnauthorizedObjectResult(new { message = Messages.LoginRequired });
            return;
        }

        if (!user.IsAdmin)
        {
            context.Result = new ObjectResult(new { message = Messages.AdminOnly })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        await next();
    }
}
