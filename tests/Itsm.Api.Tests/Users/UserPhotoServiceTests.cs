using Itsm.Api.Domain;
using Itsm.Api.Features.Users;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.Extensions.Caching.Memory;

namespace Itsm.Api.Tests.Users;

/// <summary>
/// 사용자 사진: oid가 있으면 oid로, 없으면 이메일로 Graph에 묻고, 결과(사진 없음 포함)를 기억해 같은 사람을 다시 묻지 않는다.
/// Graph 대신 가짜 IUserPhotoSource를 쓴다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class UserPhotoServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public UserPhotoServiceTests(SqlServerTestDatabase db) => _db = db;

    private sealed class FakeSource : IUserPhotoSource
    {
        public bool IsConfigured { get; init; } = true;
        public Func<string, PhotoLookupResult> Answer { get; init; } = _ => new(PhotoLookupStatus.NotFound);
        public List<string> Asked { get; } = [];

        public Task<PhotoLookupResult> GetAsync(string userKey, CancellationToken ct)
        {
            Asked.Add(userKey);
            return Task.FromResult(Answer(userKey));
        }
    }

    private static readonly UserPhoto Jpeg = new([0xFF, 0xD8, 0xFF], "image/jpeg");

    private async Task<User> NewUserAsync(string? oid)
    {
        await using var db = _db.CreateContext();
        var user = new User
        {
            Name = "사진테스트",
            Email = $"photo-{Guid.NewGuid():N}@example.com",
            Department = "IT",
            EntraObjectId = oid,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task oid가_있으면_oid로_묻고_사진을_기억한다()
    {
        var oid = Guid.NewGuid().ToString();
        var user = await NewUserAsync(oid);
        var source = new FakeSource { Answer = _ => new(PhotoLookupStatus.Found, Jpeg) };
        var cache = new MemoryCache(new MemoryCacheOptions());

        await using var db = _db.CreateContext();
        var service = new UserPhotoService(db, source, cache);

        Assert.Same(Jpeg, await service.GetAsync(user.Id, default));
        Assert.Same(Jpeg, await service.GetAsync(user.Id, default));
        Assert.Equal([oid], source.Asked); // 두 번째는 기억한 것
    }

    [Fact]
    public async Task oid가_없으면_이메일로_묻고_사진_없음도_기억한다()
    {
        var user = await NewUserAsync(oid: null);
        var source = new FakeSource();
        var cache = new MemoryCache(new MemoryCacheOptions());

        await using var db = _db.CreateContext();
        var service = new UserPhotoService(db, source, cache);

        Assert.Null(await service.GetAsync(user.Id, default));
        Assert.Null(await service.GetAsync(user.Id, default));
        Assert.Equal([user.Email], source.Asked);
    }

    [Fact]
    public async Task 설정이_없거나_없는_사용자면_묻지_않고_null()
    {
        var user = await NewUserAsync(oid: null);
        await using var db = _db.CreateContext();

        var notConfigured = new FakeSource { IsConfigured = false };
        Assert.Null(await new UserPhotoService(db, notConfigured, new MemoryCache(new MemoryCacheOptions())).GetAsync(user.Id, default));
        Assert.Empty(notConfigured.Asked);

        var source = new FakeSource();
        Assert.Null(await new UserPhotoService(db, source, new MemoryCache(new MemoryCacheOptions())).GetAsync(int.MaxValue, default));
        Assert.Empty(source.Asked);
    }
}
