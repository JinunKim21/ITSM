using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Shared.Auth;

/// <summary>
/// 개발 전용 인증: 모든 요청을 설정(DevAuth:UserEmail)에 적힌 사용자로 로그인시킨다.
/// Entra ID 연동 전까지 "현재 로그인 사용자"를 흉내 내기 위한 것으로, Program.cs에서 DevAuth:Enabled=true일 때만 등록한다
/// (appsettings.Development.json에만 켜져 있음). Entra ID를 붙일 때는 이 등록을
/// AddMicrosoftIdentityWebApi(...) 등으로 바꾸면 되고, ICurrentUser 쪽은 그대로 동작한다.
/// </summary>
public class DevAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Dev";

    private readonly IConfiguration _config;

    public DevAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration config)
        : base(options, logger, encoder)
    {
        _config = config;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var email = _config["DevAuth:UserEmail"];
        if (string.IsNullOrWhiteSpace(email))
            return Task.FromResult(AuthenticateResult.Fail("DevAuth:UserEmail이 설정되지 않았습니다."));

        // Entra 토큰과 같은 클레임 이름을 쓴다(preferred_username = UPN/이메일).
        var identity = new ClaimsIdentity([new Claim("preferred_username", email)], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
