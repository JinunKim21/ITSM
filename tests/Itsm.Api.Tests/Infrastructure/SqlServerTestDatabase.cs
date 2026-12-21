using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Itsm.Api.Tests.Infrastructure;

/// <summary>
/// 테스트 실행마다 LocalDB에 새 데이터베이스(ItsmTests_xxx)를 만들고 마이그레이션 + 시드를 적용한 뒤, 끝나면 지운다.
/// rowversion 같은 SQL Server 고유 동작은 EF InMemory/SQLite로는 흉내 낼 수 없어서 실제 SQL Server(LocalDB)를 쓴다.
/// </summary>
public sealed class SqlServerTestDatabase : IAsyncLifetime
{
    public string ConnectionString { get; } =
        $"Server=(localdb)\\MSSQLLocalDB;Database=ItsmTests_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";

    public AppDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .AddInterceptors(interceptors)
            .Options;
        return new AppDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await SeedData.EnsureSeededAsync(db); // 마이그레이션 적용 + 시드 사용자/티켓
    }

    public async Task DisposeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>테스트 전용 티켓을 하나 만든다(시드 티켓과 섞이지 않게).</summary>
    public async Task<int> CreateTicketAsync(TicketStatus status, DateTime? resolvedAt = null)
    {
        await using var db = CreateContext();
        var requester = await db.Users.OrderBy(u => u.Id).FirstAsync();
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            TicketNumber = $"T-{Guid.NewGuid():N}"[..20],
            Title = "동시성 테스트",
            Description = "동시성 테스트",
            RequesterId = requester.Id,
            SystemId = await db.TicketSystems.OrderBy(s => s.Id).Select(s => s.Id).FirstAsync(),
            CategoryId = await db.TicketCategories.OrderBy(c => c.Id).Select(c => c.Id).FirstAsync(),
            Priority = TicketPriority.Normal,
            Status = status,
            CreatedAt = now.AddDays(-40),
            UpdatedAt = now.AddDays(-40),
            ResolvedAt = resolvedAt
        };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket.Id;
    }

    public async Task<int> AnyUserIdAsync()
    {
        await using var db = CreateContext();
        return await db.Users.OrderBy(u => u.Id).Select(u => u.Id).FirstAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerTestDatabase>
{
    public const string Name = "SqlServer";
}
