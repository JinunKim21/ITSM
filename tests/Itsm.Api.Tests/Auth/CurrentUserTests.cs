using System.Security.Claims;
using Itsm.Api.Data;
using Itsm.Api.Shared.Auth;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Auth;

/// <summary>
/// 현재 사용자 찾기: oid → 이메일 순으로 찾고, Entra로 처음 로그인한 직원은 사용자로 자동 등록한다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class CurrentUserTests
{
    private readonly SqlServerTestDatabase _db;

    public CurrentUserTests(SqlServerTestDatabase db) => _db = db;

    private static CurrentUser For(AppDbContext db, params Claim[] claims)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        return new CurrentUser(http, db);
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
