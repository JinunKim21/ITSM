using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared.Auth;

namespace Itsm.Api.Tests.Infrastructure;

/// <summary>서비스를 직접 생성하는 테스트용 ICurrentUser. userId가 null이면 로그인 안 한 상태.</summary>
public sealed class FixedCurrentUser(AppDbContext db, int? userId) : ICurrentUser
{
    public async Task<User?> GetAsync(CancellationToken ct = default) =>
        userId == null ? null : await db.Users.FindAsync([userId.Value], ct);
}
