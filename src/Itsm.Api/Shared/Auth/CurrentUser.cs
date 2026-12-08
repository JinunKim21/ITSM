using System.Security.Claims;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Shared.Auth;

/// <summary>
/// 현재 요청을 보낸 로그인 사용자(DB의 User). 컨트롤러/서비스는 "누가 했는지"를 요청 바디가 아니라 여기서 얻는다.
/// 인증 방식(지금은 개발용 DevAuthenticationHandler, 나중엔 Entra ID JWT)과 무관하게 ClaimsPrincipal만 보고 찾으므로
/// Entra ID를 붙일 때 이 클래스는 바꿀 필요가 없다.
/// </summary>
public interface ICurrentUser
{
    /// <summary>로그인 사용자. 인증되지 않았거나 DB에 대응하는 User가 없으면 null.</summary>
    Task<User?> GetAsync(CancellationToken ct = default);
}

public class CurrentUser : ICurrentUser
{
    // Entra ID 액세스 토큰의 사용자 객체 ID 클레임. Microsoft.Identity.Web은 긴 URI 형태로 매핑하기도 해서 둘 다 본다.
    private const string ObjectIdClaim = "oid";
    private const string ObjectIdClaimLong = "http://schemas.microsoft.com/identity/claims/objectidentifier";

    private readonly IHttpContextAccessor _http;
    private readonly AppDbContext _db;
    private User? _cached;
    private bool _resolved;

    public CurrentUser(IHttpContextAccessor http, AppDbContext db)
    {
        _http = http;
        _db = db;
    }

    public async Task<User?> GetAsync(CancellationToken ct = default)
    {
        if (_resolved) return _cached;
        _cached = await ResolveAsync(ct);
        _resolved = true;
        return _cached;
    }

    private async Task<User?> ResolveAsync(CancellationToken ct)
    {
        var principal = _http.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true) return null;

        // 1) Entra 객체 ID로 연결된 사용자
        var oid = principal.FindFirstValue(ObjectIdClaim) ?? principal.FindFirstValue(ObjectIdClaimLong);
        if (!string.IsNullOrEmpty(oid))
        {
            var byOid = await _db.Users.FirstOrDefaultAsync(u => u.EntraObjectId == oid, ct);
            if (byOid != null) return byOid;
        }

        // 2) 이메일(UPN)로 찾는다 — 개발용 인증, 그리고 Entra 첫 로그인 시 기존 사용자와 연결하는 경로.
        var email = principal.FindFirstValue("preferred_username")
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue(ClaimTypes.Upn);
        if (string.IsNullOrEmpty(email)) return null;

        var byEmail = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (byEmail != null && !string.IsNullOrEmpty(oid) && byEmail.EntraObjectId == null)
        {
            // Entra 첫 로그인: 이메일로 찾은 기존 사용자에 객체 ID를 연결해 두면 이후엔 1)로 바로 찾는다.
            byEmail.EntraObjectId = oid;
            await _db.SaveChangesAsync(ct);
        }
        return byEmail;
    }
}
