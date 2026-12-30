using Itsm.Api.Domain;
using Itsm.Api.Features.Users;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Itsm.Api.Tests.Users;

/// <summary>
/// 사람 검색: 디렉터리 결과에 이미 있는 ITSM 사용자 id를 붙이고, 고른 디렉터리 사용자만 DB에 만든다(있으면 연결·갱신).
/// Graph 대신 가짜 IUserDirectory를 쓴다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class UserDirectoryServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public UserDirectoryServiceTests(SqlServerTestDatabase db) => _db = db;

    private sealed class FakeDirectory : IUserDirectory
    {
        public bool IsConfigured { get; init; } = true;
        public List<DirectoryUser> Users { get; init; } = [];
        public bool Fail { get; init; }

        public Task<IReadOnlyList<DirectoryUser>> SearchAsync(string query, int top, CancellationToken ct) =>
            Fail
                ? throw new DirectoryUnavailableException("fail")
                : Task.FromResult<IReadOnlyList<DirectoryUser>>(Users.Where(u => u.Name.StartsWith(query)).Take(top).ToList());

        public Task<DirectoryUser?> GetAsync(string objectId, CancellationToken ct) =>
            Fail
                ? throw new DirectoryUnavailableException("fail")
                : Task.FromResult(Users.FirstOrDefault(u => u.ObjectId == objectId));
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    private static DirectoryUser NewDirectoryUser(string name, string? email = null) =>
        new(Guid.NewGuid().ToString(), name, email ?? $"dir-{Unique()}@example.com", "IT지원팀", "(주)바텍", "매니저");

    private async Task<User> AddUserAsync(string name, string email, string? oid = null, string department = "")
    {
        await using var db = _db.CreateContext();
        var user = new User { Name = name, Email = email, Department = department, EntraObjectId = oid };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private UserDirectoryService NewService(Itsm.Api.Data.AppDbContext db, IUserDirectory dir) =>
        new(db, dir, NullLogger<UserDirectoryService>.Instance);

    [Fact]
    public async Task 검색은_디렉터리_결과에_기존_사용자_id를_붙인다()
    {
        var prefix = "검" + Unique();
        var linked = NewDirectoryUser(prefix + "가");
        var byEmail = NewDirectoryUser(prefix + "나");
        var fresh = NewDirectoryUser(prefix + "다");
        var linkedUser = await AddUserAsync("예전이름", $"old-{Unique()}@example.com", linked.ObjectId);
        var emailUser = await AddUserAsync("이메일만", byEmail.Email.ToUpperInvariant());

        await using var db = _db.CreateContext();
        var result = await NewService(db, new FakeDirectory { Users = [linked, byEmail, fresh] }).SearchAsync(prefix, default);

        Assert.Equal(3, result.Count);
        Assert.Equal(linkedUser.Id, result.Single(r => r.EntraObjectId == linked.ObjectId).UserId);
        Assert.Equal(emailUser.Id, result.Single(r => r.EntraObjectId == byEmail.ObjectId).UserId);
        Assert.Null(result.Single(r => r.EntraObjectId == fresh.ObjectId).UserId);
        Assert.Equal(prefix + "가", result.Single(r => r.EntraObjectId == linked.ObjectId).Name); // 이름은 디렉터리 값
    }

    [Fact]
    public async Task 디렉터리가_없거나_실패하면_DB_사용자로_찾는다()
    {
        var name = "로컬" + Unique();
        var user = await AddUserAsync(name, $"local-{Unique()}@example.com");

        foreach (var dir in new[] { new FakeDirectory { IsConfigured = false }, new FakeDirectory { Fail = true } })
        {
            await using var db = _db.CreateContext();
            var result = await NewService(db, dir).SearchAsync(name[..4], default);
            Assert.Contains(result, r => r.UserId == user.Id);
        }
    }

    [Fact]
    public async Task 빈_검색어는_빈_결과()
    {
        await using var db = _db.CreateContext();
        Assert.Empty(await NewService(db, new FakeDirectory()).SearchAsync("  ", default));
    }

    [Fact]
    public async Task 고른_디렉터리_사용자가_없으면_새로_만든다()
    {
        var d = NewDirectoryUser("새사람" + Unique());

        await using (var db = _db.CreateContext())
        {
            var result = await NewService(db, new FakeDirectory { Users = [d] }).EnsureFromDirectoryAsync(d.ObjectId.ToUpperInvariant(), default);
            Assert.True(result.Succeeded);
            Assert.Equal(d.Name, result.Value!.Name);
        }

        await using var check = _db.CreateContext();
        var saved = await check.Users.SingleAsync(u => u.EntraObjectId == d.ObjectId); // 소문자 형식으로 저장
        Assert.Equal(d.Email, saved.Email);
        Assert.Equal("IT지원팀", saved.Department);
        Assert.Equal("(주)바텍", saved.Company);

        // 두 번째는 같은 행
        await using var again = _db.CreateContext();
        var second = await NewService(again, new FakeDirectory { Users = [d] }).EnsureFromDirectoryAsync(d.ObjectId, default);
        Assert.Equal(saved.Id, second.Value!.Id);
    }

    [Fact]
    public async Task 같은_이메일의_기존_사용자에_oid를_연결하고_이름_부서를_맞춘다()
    {
        var d = NewDirectoryUser("디렉터리이름" + Unique());
        var existing = await AddUserAsync("시드이름", d.Email);

        await using (var db = _db.CreateContext())
        {
            var result = await NewService(db, new FakeDirectory { Users = [d] }).EnsureFromDirectoryAsync(d.ObjectId, default);
            Assert.Equal(existing.Id, result.Value!.Id);
        }

        await using var check = _db.CreateContext();
        var saved = await check.Users.SingleAsync(u => u.Id == existing.Id);
        Assert.Equal(d.ObjectId, saved.EntraObjectId);
        Assert.Equal(d.Name, saved.Name);
        Assert.Equal("IT지원팀", saved.Department);
        Assert.Equal("(주)바텍", saved.Company);
    }

    [Fact]
    public async Task 디렉터리에_없거나_형식이_틀리거나_실패하면_오류()
    {
        await using var db = _db.CreateContext();

        var notFound = await NewService(db, new FakeDirectory()).EnsureFromDirectoryAsync(Guid.NewGuid().ToString(), default);
        Assert.Equal(ServiceErrorType.NotFound, notFound.ErrorType);

        var bad = await NewService(db, new FakeDirectory()).EnsureFromDirectoryAsync("../me", default);
        Assert.Equal(ServiceErrorType.BadRequest, bad.ErrorType);

        var down = await NewService(db, new FakeDirectory { Fail = true }).EnsureFromDirectoryAsync(Guid.NewGuid().ToString(), default);
        Assert.Equal(ServiceErrorType.Unavailable, down.ErrorType);

        var off = await NewService(db, new FakeDirectory { IsConfigured = false }).EnsureFromDirectoryAsync(Guid.NewGuid().ToString(), default);
        Assert.Equal(ServiceErrorType.Unavailable, off.ErrorType);
    }
}
