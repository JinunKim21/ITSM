using Itsm.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Itsm.Api.Features.Users;

public interface IUserPhotoService
{
    /// <summary>사용자 사진. 없거나 가져올 수 없으면 null(화면은 이름 첫 글자).</summary>
    Task<UserPhoto?> GetAsync(int userId, CancellationToken ct);
}

/// <summary>
/// 사용자 사진을 Graph(IUserPhotoSource)에서 가져와 메모리에 기억해 둔다 — 게시판 한 화면에 같은 사람이 여러 번 나오고 30초마다 다시 그려지므로.
/// "사진 없음"도 기억한다(사진 없는 사람마다 매번 Graph를 부르지 않게). 오류는 잠깐만 기억해서 권한을 고치면 곧 반영된다.
/// 서버를 다시 띄우면 비워진다. 사진을 바꾼 사람은 최대 약 7시간(서버 6시간 + 브라우저 1시간),
/// 사진을 처음 올렸거나 이메일이 바뀐 사람은 최대 약 1시간(서버 1시간 + 브라우저 5분) 뒤에 반영된다.
/// "사진 없음"을 짧게 두는 이유: 처음 올린 사진·이메일 수정이 늦게 보이는 쪽이 더 눈에 띄고, 다시 묻는 비용은 이 규모에서 무시할 만하다.
/// </summary>
public class UserPhotoService : IUserPhotoService
{
    internal static readonly TimeSpan FoundTtl = TimeSpan.FromHours(6);
    internal static readonly TimeSpan NotFoundTtl = TimeSpan.FromHours(1);
    internal static readonly TimeSpan FailedTtl = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _db;
    private readonly IUserPhotoSource _source;
    private readonly IMemoryCache _cache;

    public UserPhotoService(AppDbContext db, IUserPhotoSource source, IMemoryCache cache)
    {
        _db = db;
        _source = source;
        _cache = cache;
    }

    // null(사진 없음)도 기억하려고 한 번 감싼다.
    private sealed record CachedPhoto(UserPhoto? Photo);

    public async Task<UserPhoto?> GetAsync(int userId, CancellationToken ct)
    {
        if (!_source.IsConfigured) return null;

        var cacheKey = $"user-photo:{userId}";
        if (_cache.TryGetValue(cacheKey, out CachedPhoto? cached) && cached != null)
            return cached.Photo;

        var user = await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.EntraObjectId, u.Email })
            .FirstOrDefaultAsync(ct);
        if (user == null) return null;

        // oid가 있으면 oid로(로그인한 적 있는 사람), 없으면 이메일(UPN)로 찾는다. 이메일이 UPN과 다르면 못 찾는다 → 첫 글자.
        var key = !string.IsNullOrWhiteSpace(user.EntraObjectId) ? user.EntraObjectId : user.Email;
        if (string.IsNullOrWhiteSpace(key)) return null;

        var result = await _source.GetAsync(key, ct);
        var ttl = result.Status switch
        {
            PhotoLookupStatus.Found => FoundTtl,
            PhotoLookupStatus.NotFound => NotFoundTtl,
            _ => FailedTtl,
        };
        _cache.Set(cacheKey, new CachedPhoto(result.Photo), ttl);
        return result.Photo;
    }
}
