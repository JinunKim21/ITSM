using System.Security.Claims;
using Itsm.Api.Data;
using Itsm.Api.Features.Users;
using Itsm.Api.Shared.Auth;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Itsm.Api.Tests.Auth;

/// <summary>
/// 현재 사용자 찾기: oid → 이메일 순으로 찾고, Entra로 처음 로그인한 직원은 사용자로 자동 등록한다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class CurrentUserTests
{
    private readonly SqlServerTestDatabase _db;

    public CurrentUserTests(SqlServerTestDatabase db) => _db = db;

    private static CurrentUser For(AppDbContext db, params Claim[] claims) => ForDirectory(db, new FakeDirectory { IsConfigured = false }, claims);

    private static CurrentUser ForDirectory(AppDbContext db, FakeDirectory directory, params Claim[] claims)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        return new CurrentUser(http, db, directory, directory.Cache);
    }

    private sealed class FakeDirectory : IUserDirectory
    {
        public bool IsConfigured { get; init; } = true;
        public string Department { get; init; } = "";
        public string Company { get; init; } = "";
        public Exception? Error { get; init; }
        public int Calls { get; private set; }
        /// <summary>서버 전체가 함께 쓰는 캐시 — 요청이 바뀌어도 유지된다.</summary>
        public MemoryCache Cache { get; } = new(new MemoryCacheOptions());

        public Task<IReadOnlyList<DirectoryUser>> SearchAsync(string query, int top, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<DirectoryUser?> GetAsync(string objectId, CancellationToken ct)
        {
            Calls++;
            return Error != null
                ? throw Error
                : Task.FromResult<DirectoryUser?>(new(objectId, "디렉터리 이름", "x@example.com", Department, Company, null));
        }
    }

    private async Task<string> DepartmentOfAsync(string oid)
    {
        await using var db = _db.CreateContext();
        return await db.Users.Where(u => u.EntraObjectId == oid).Select(u => u.Department).SingleAsync();
    }

    private async Task<string> CompanyOfAsync(string oid)
    {
        await using var db = _db.CreateContext();
        return await db.Users.Where(u => u.EntraObjectId == oid).Select(u => u.Company).SingleAsync();
    }

    [Fact]
    public async Task 처음_로그인하면_부서와_회사를_디렉터리에서_채운다()
    {
        var oid = Guid.NewGuid().ToString();
        var directory = new FakeDirectory { Department = "정보전략팀", Company = "(주)바텍" };
        await using var db = _db.CreateContext();

        var user = await ForDirectory(db, directory, new("oid", oid), new("preferred_username", NewEmail()), new("name", "홍길동")).GetAsync();

        Assert.Equal("정보전략팀", user!.Department);
        Assert.Equal("홍길동", user.Name);
        Assert.Equal("정보전략팀", await DepartmentOfAsync(oid));
        Assert.Equal("(주)바텍", await CompanyOfAsync(oid));
    }

    [Theory]
    [InlineData("", "", "정보전략팀", "(주)바텍", 1)]          // 예전에 빈 값으로 등록된 사람도 다음 접속 때 채워진다
    [InlineData("기존팀", "", "기존팀", "(주)바텍", 1)]        // 회사만 비어 있으면 회사만
    [InlineData("기존팀", "기존회사", "기존팀", "기존회사", 0)] // 둘 다 있으면 묻지도 않는다
    public async Task 이미_등록된_사람은_비어_있는_것만_채운다(
        string department, string company, string expectedDepartment, string expectedCompany, int calls)
    {
        var oid = Guid.NewGuid().ToString();
        await using var db = _db.CreateContext();
        db.Users.Add(new() { Name = "기존", Email = NewEmail(), Department = department, Company = company, EntraObjectId = oid });
        await db.SaveChangesAsync();
        var directory = new FakeDirectory { Department = "정보전략팀", Company = "(주)바텍" };

        await ForDirectory(db, directory, new Claim("oid", oid)).GetAsync();

        Assert.Equal(expectedDepartment, await DepartmentOfAsync(oid));
        Assert.Equal(expectedCompany, await CompanyOfAsync(oid));
        Assert.Equal(calls, directory.Calls);
    }

    public static TheoryData<Exception?> 부서를_못_얻는_경우 => new()
    {
        null, // 디렉터리에도 부서가 없음
        new DirectoryUnavailableException("실패"),
        new OperationCanceledException("시간 초과"),
    };

    [Theory]
    [MemberData(nameof(부서를_못_얻는_경우))]
    public async Task 부서를_못_얻어도_로그인되고_요청마다_다시_묻지_않는다(Exception? error)
    {
        var oid = Guid.NewGuid().ToString();
        var email = NewEmail();
        var directory = new FakeDirectory { Error = error };

        for (var i = 0; i < 2; i++)
        {
            await using var db = _db.CreateContext();
            Assert.NotNull(await ForDirectory(db, directory, new("oid", oid), new("preferred_username", email)).GetAsync());
        }

        Assert.Equal("", await DepartmentOfAsync(oid));
        Assert.Equal(1, directory.Calls);
    }

    private static string NewEmail() => $"new-{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Entra로_처음_로그인한_직원은_자동_등록된다()
    {
        var email = NewEmail();
        var oid = Guid.NewGuid().ToString();

        await using (var db = _db.CreateContext())
        {
            var user = await For(db, new("oid", oid), new("preferred_username", email), new("name", "홍길동")).GetAsync();
            Assert.NotNull(user);
            Assert.Equal("홍길동", user.Name);
            Assert.Equal(email, user.Email);
            Assert.Equal(oid, user.EntraObjectId);
            Assert.False(user.IsAdmin);
        }

        // 다음 로그인은 oid로 같은 사용자를 찾는다(중복 생성 없음).
        await using (var db = _db.CreateContext())
        {
            var again = await For(db, new("oid", oid), new("preferred_username", email)).GetAsync();
            Assert.NotNull(again);
            Assert.Equal(1, await db.Users.CountAsync(u => u.Email == email));
        }
    }

    [Fact]
    public async Task 이미_있는_사용자는_이메일로_찾아_oid를_연결한다()
    {
        await using var db = _db.CreateContext();
        var existing = await db.Users.FirstAsync(u => u.EntraObjectId == null);
        var oid = Guid.NewGuid().ToString();

        var user = await For(db, new("oid", oid), new("preferred_username", existing.Email)).GetAsync();

        Assert.Equal(existing.Id, user!.Id);
        await using var check = _db.CreateContext();
        Assert.Equal(oid, (await check.Users.SingleAsync(u => u.Id == existing.Id)).EntraObjectId);
    }

    [Fact]
    public async Task oid가_없으면_자동_등록하지_않는다()
    {
        // 개발용 인증처럼 이메일만 있는 경우: 없는 사람은 만들지 않는다.
        await using var db = _db.CreateContext();
        var email = NewEmail();

        var user = await For(db, new Claim("preferred_username", email)).GetAsync();

        Assert.Null(user);
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
    }
}
