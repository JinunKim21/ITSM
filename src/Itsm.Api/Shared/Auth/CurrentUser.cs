using System.Security.Claims;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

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

    /// <summary>부서·회사를 물을 때 기다리는 최대 시간 — 디렉터리가 느려도 화면이 오래 멈추지 않게.</summary>
    private static readonly TimeSpan DirectoryTimeout = TimeSpan.FromSeconds(3);

    private readonly IHttpContextAccessor _http;
    private readonly AppDbContext _db;
    private readonly IUserDirectory _directory;
    private readonly IMemoryCache _cache;
    private const int MaxLength = 200; // Users.Department·Company 열 길이
    private User? _cached;
    private bool _resolved;

    public CurrentUser(IHttpContextAccessor http, AppDbContext db, IUserDirectory directory, IMemoryCache cache)
    {
        _http = http;
        _db = db;
        _directory = directory;
        _cache = cache;
    }

    public async Task<User?> GetAsync(CancellationToken ct = default)
    {
        if (_resolved) return _cached;
        _cached = await ResolveAsync(ct);
        if (_cached != null) await FillFromDirectoryAsync(_cached, ct);
        _resolved = true;
        return _cached;
    }

    /// <summary>
    /// 로그인 토큰에는 부서·회사가 없어서, 비어 있는 것을 회사 디렉터리(Graph)에서 한 번 읽어 채운다. 이미 있는 값은 덮어쓰지 않는다.
    /// 디렉터리에도 값이 없는 사람이 있으므로 하루 동안은 다시 묻지 않는다. 실패해도 로그인은 그대로 되고 10분 뒤 다시 묻는다.
    /// </summary>
    private async Task FillFromDirectoryAsync(User user, CancellationToken ct)
    {
        // oid 클레임이 있는(= 진짜 Entra 로그인) 경우만 — 개발용 인증의 시드 사용자는 건드리지 않는다.
        var principal = _http.HttpContext!.User;
        var oid = principal.FindFirstValue(ObjectIdClaim) ?? principal.FindFirstValue(ObjectIdClaimLong);
        if (string.IsNullOrEmpty(oid) || user.EntraObjectId != oid
            || (!string.IsNullOrWhiteSpace(user.Department) && !string.IsNullOrWhiteSpace(user.Company))
            || !_directory.IsConfigured) return;

        var key = $"directory-lookup:{oid}";
        if (_cache.TryGetValue(key, out _)) return;
        // 묻기 전에 표시한다: 화면을 처음 열 때 동시에 오는 요청들이 저마다 묻지 않게.
        _cache.Set(key, true, TimeSpan.FromMinutes(10));

        DirectoryUser? found;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(DirectoryTimeout);
            found = await _directory.GetAsync(oid, timeout.Token);
        }
        catch (DirectoryUnavailableException)
        {
            return; // 로그는 디렉터리 쪽에서 남긴다
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return; // 시간 초과
        }

        _cache.Set(key, true, TimeSpan.FromDays(1));
        if (found == null) return;

        if (string.IsNullOrWhiteSpace(user.Department)) user.Department = Fit(found.Department);
        if (string.IsNullOrWhiteSpace(user.Company)) user.Company = Fit(found.Company);
        await _db.SaveChangesAsync(ct); // 바뀐 게 없으면 아무것도 보내지 않는다

        static string Fit(string value) => value.Length > MaxLength ? value[..MaxLength] : value;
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
            // 부서·회사는 토큰에 없다 — FillFromDirectoryAsync가 디렉터리에서 채운다.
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
