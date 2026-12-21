using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Auth;

/// <summary>
/// 브라우저 로그인/로그아웃 진입점. 화면은 API가 401을 주면 /api/auth/login?returnUrl=...로 이동시키고,
/// 헤더의 "로그아웃"은 /api/auth/logout으로 POST한다. Entra 로그인이 설정되지 않은 환경(개발용 인증)에서는
/// 로그인은 그냥 돌아가고 로그아웃은 아무것도 하지 않는다.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    /// <summary>로그아웃 후 돌아오는 화면(React 라우트). /api/me를 부르지 않아 다시 로그인으로 튕기지 않는다.</summary>
    private const string SignedOutPath = "/signed-out";

    private readonly IAuthenticationSchemeProvider _schemes;

    public AuthController(IAuthenticationSchemeProvider schemes) => _schemes = schemes;

    // GET /api/auth/login?returnUrl=/tickets/12
    [HttpGet("login")]
    public async Task<IActionResult> Login([FromQuery] string? returnUrl)
    {
        // 다른 사이트로 튕겨 보내는 데 쓰이지 않도록(open redirect) 이 사이트 안의 경로만 허용한다.
        var target = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/";

        if (!await EntraEnabledAsync())
        {
            // 개발용 인증이면 이미 로그인 상태다. 인증이 아예 없으면 갈 곳이 없으므로 안내만.
            return User.Identity?.IsAuthenticated == true
                ? LocalRedirect(target)
                : NotFound(new { message = Messages.LoginNotConfigured });
        }

        return Challenge(new AuthenticationProperties { RedirectUri = target }, OpenIdConnectDefaults.AuthenticationScheme);
    }

    // POST /api/auth/logout — 쿠키를 지우고 Entra에서도 로그아웃한 뒤 /signed-out(로그아웃 안내 화면)으로 돌아온다.
    // 첫 화면("/")으로 보내면 화면이 /api/me 401을 받고 곧바로 다시 Microsoft 로그인으로 가 버려 로그아웃된 걸 볼 수 없다.
    // 개발용 인증은 로그아웃이 없으므로(다음 요청도 같은 사용자) 안내 화면 없이 첫 화면으로.
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (!await EntraEnabledAsync())
            return LocalRedirect("/");

        return SignOut(
            new AuthenticationProperties { RedirectUri = SignedOutPath },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);
    }

    private async Task<bool> EntraEnabledAsync() =>
        await _schemes.GetSchemeAsync(OpenIdConnectDefaults.AuthenticationScheme) != null;
}
