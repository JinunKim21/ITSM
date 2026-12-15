using System.Security.Claims;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Shared.Auth;

/// <summary>
/// 현재 요청을 보낸 로그인 사용자(DB의 User). 컨트롤러/서비스는 "누가 했는지"를 요청 바디가 아니라 여기서 얻는다.
/// 인증 방식(개발용 DevAuthenticationHandler, Entra ID 쿠키 로그인, 나중의 Bearer 토큰)과 무관하게 ClaimsPrincipal만 보고 찾는다.
/// Entra로 처음 로그인한 직원은 여기서 User로 자동 등록된다.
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
        if (byEmail != null) return byEmail;

        // 3) Entra로 처음 로그인한 직원은 사용자로 자동 등록한다(전사 직원이 요청자로 쓰는 시스템이라 미리 등록받지 않음).
        //    oid가 있는(= 진짜 Entra 토큰) 경우만 — 개발용 인증에서 없는 이메일을 넣으면 예전처럼 null.
        if (string.IsNullOrEmpty(oid)) return null;
        return await CreateUserAsync(oid, email, principal.FindFirstValue("name") ?? principal.FindFirstValue(ClaimTypes.Name), ct);
    }

    private async Task<User?> CreateUserAsync(string oid, string email, string? name, CancellationToken ct)
    {
        var user = new User
        {
            Name = string.IsNullOrWhiteSpace(name) ? email : name.Trim(),
            Email = email,
            // 부서는 기본 토큰에 없다. 필요해지면 Graph(User.Read.All)로 채울 것 — 지금은 빈 값.
            Department = "",
            EntraObjectId = oid,
        };
        _db.Users.Add(user);
        try
        {
            await _db.SaveChangesAsync(ct);
            return user;
        }
        catch (DbUpdateException)
        {
            // 같은 사람의 첫 요청 여러 개가 동시에 들어와 다른 요청이 먼저 만들었다(이메일·oid 유니크 인덱스).
            // 실패한 Add를 떼어 내야 같은 DbContext의 이후 저장이 깨지지 않는다.
            _db.Entry(user).State = EntityState.Detached;
            return await _db.Users.FirstOrDefaultAsync(u => u.EntraObjectId == oid || u.Email == email, ct);
        }
    }
}
