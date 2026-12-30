using System.Globalization;
using System.Security.Cryptography;
using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;

namespace Itsm.Api.Shared.Diagnostics;

/// <summary>
/// 아무도 처리하지 않은 예외를 오류 번호와 함께 로그에 남기고, 500 <c>{ message, errorId }</c>로 응답한다.
/// 사용자가 화면에 보인 번호를 알려 주면 로그에서 바로 찾을 수 있다. 예외 내용은 응답에 넣지 않는다.
/// </summary>
public sealed class UnexpectedErrorHandler(ILogger<UnexpectedErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        // 사용자가 화면을 떠나 요청이 취소되면 진행 중이던 DB 조회가 SqlException으로 끝난다 — 오류가 아니고 받을 사람도 없다.
        if (http.RequestAborted.IsCancellationRequested)
        {
            http.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var errorId = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        logger.LogError(exception, "예상하지 못한 오류 {ErrorId}: {Method} {Path} (사용자 {User})",
            errorId, http.Request.Method, http.Request.Path, UserLabel(http));

        // 요청 언어는 뒤쪽 미들웨어(UseRequestLocalization)에서 정해져 여기까지 이어지지 않으므로 다시 맞춘다.
        if (http.Features.Get<IRequestCultureFeature>() is { } culture)
            CultureInfo.CurrentUICulture = culture.RequestCulture.UICulture;
        var message = Messages.UnexpectedError(errorId);

        http.Response.StatusCode = StatusCodes.Status500InternalServerError;
        if (http.Request.Path.StartsWithSegments("/api"))
        {
            await http.Response.WriteAsJsonAsync(new { message, errorId }, ct);
        }
        else
        {
            // 로그인에서 돌아오는 주소(/signin-oidc) 등 브라우저가 직접 여는 주소
            http.Response.ContentType = "text/plain; charset=utf-8";
            await http.Response.WriteAsync(message, ct);
        }
        return true;
    }

    /// <summary>로그에 남길 로그인 계정. DB 오류 중일 수 있어 DB가 아니라 클레임에서 읽는다.</summary>
    public static string UserLabel(HttpContext http) =>
        http.User.FindFirst("preferred_username")?.Value ?? http.User.Identity?.Name ?? "-";
}
