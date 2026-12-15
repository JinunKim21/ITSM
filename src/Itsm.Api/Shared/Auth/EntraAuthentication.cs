using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;

namespace Itsm.Api.Shared.Auth;

/// <summary>
/// 브라우저용 Entra ID 로그인: 서버가 OpenID Connect(인가 코드 흐름)로 로그인을 처리하고 HttpOnly 쿠키를 발급한다.
/// 브라우저(React)는 토큰을 들지 않는다 — 스크립트가 끼어들어도 들고 나갈 토큰이 없게 하려는 것(BFF 방식).
/// 나중에 모바일 앱·에이전트가 API를 직접 부를 때는 Bearer 토큰 검사(AddMicrosoftIdentityWebApi)를 옆에 추가한다.
///
/// 설정: AzureAd:TenantId / ClientId (appsettings), AzureAd:ClientSecret (개발 user-secrets, 운영 환경 변수 AzureAd__ClientSecret).
/// 앱 등록의 리디렉션 URI(웹 플랫폼): {사이트 주소}/signin-oidc, {사이트 주소}/signout-callback-oidc.
/// </summary>
public static class EntraAuthentication
{
    /// <summary>로그인 화면으로 보내지 않고 통과시키는 API 경로 — 로그인 시작 엔드포인트 자신.</summary>
    private const string LoginPath = "/api/auth/login";

    public static void AddEntraCookieAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApp(configuration.GetSection("AzureAd"));

        services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            // 인가 코드 흐름(클라이언트 암호 사용) — 앱 등록에서 "ID 토큰(암시적 흐름)"을 켤 필요가 없다.
            options.ResponseType = "code";

            options.Events ??= new OpenIdConnectEvents();
            var previous = options.Events.OnRedirectToIdentityProvider;
            options.Events.OnRedirectToIdentityProvider = async context =>
            {
                // /api 호출(fetch)은 로그인 페이지로 302 하지 않고 401만 준다 — 화면(React)이 받아서 로그인으로 보낸다.
                if (IsApiRequest(context.Request) && !context.Request.Path.StartsWithSegments(LoginPath))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.HandleResponse();
                    return;
                }
                if (previous != null) await previous(context);
            };
        });

        services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
        {
            options.Cookie.Name = "itsm.auth";
            options.Cookie.HttpOnly = true;
            // Lax: 다른 사이트에서 보내는 POST에는 쿠키가 실리지 않아 CSRF 대부분을 막는다.
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            // 하루 근무 기준. 쓰는 동안은 연장되고, 만료돼도 Entra 세션이 살아 있으면 보통 다시 묻지 않고 로그인된다.
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;

            options.Events.OnRedirectToLogin = context => ApiStatusOrRedirect(context, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => ApiStatusOrRedirect(context, StatusCodes.Status403Forbidden);
        });
    }

    private static bool IsApiRequest(HttpRequest request) => request.Path.StartsWithSegments("/api");

    private static Task ApiStatusOrRedirect(RedirectContext<CookieAuthenticationOptions> context, int apiStatus)
    {
        if (IsApiRequest(context.Request))
            context.Response.StatusCode = apiStatus;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }
}
