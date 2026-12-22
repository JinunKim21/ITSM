using Itsm.Api.Domain;
using Itsm.Api.Features.Board;
using Itsm.Api.Features.Sla;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Board;

/// <summary>게시판 기본 조회는 종료된 지 7일 이내인 종료 티켓만, includeAllClosed면 전부.</summary>
[Collection(SqlServerCollection.Name)]
public class RecentClosedFilterTests
{
    private readonly SqlServerTestDatabase _db;

    public RecentClosedFilterTests(SqlServerTestDatabase db) => _db = db;

    /// <summary>테스트 티켓을 만들고 번호를 돌려준다(목록에서 번호 검색으로 찾음 — 시드 티켓과 섞이지 않게).</summary>
    private async Task<string> CreateTicketAsync(TicketStatus status, DateTime? closedAt, DateTime updatedAt)
    {
        var id = await _db.CreateTicketAsync(status);
        await using var db = _db.CreateContext();
        var ticket = await db.Tickets.SingleAsync(t => t.Id == id);
        ticket.ClosedAt = closedAt;
        ticket.UpdatedAt = updatedAt;
        await db.SaveChangesAsync();
        return ticket.TicketNumber;
    }

    /// <summary>
    /// 검색어 없이 조회한 목록에 이 티켓이 있는지. 목록이 길면 페이지(최대 500건)에서 잘릴 수 있어서
    /// 상태 필터로 좁히고, 테스트 티켓은 UpdatedAt이 과거라 뒤로 밀리므로 오래된 순으로 정렬한다.
    /// </summary>
    private async Task<bool> IsListedAsync(int ticketId, TicketStatus status, bool includeAllClosed)
    {
        await using var db = _db.CreateContext();
        var service = new BoardService(db, new SlaCalculator(db));
        var result = await service.GetTicketListAsync(new TicketListQuery
        {
            Status = [status],
            IncludeAllClosed = includeAllClosed,
            SortDir = "asc",
            PageSize = 500
        });
        return result.Groups.SelectMany(g => g.Items).Any(i => i.Id == ticketId);
    }

    private async Task<bool> IsFoundBySearchAsync(string ticketNumber)
    {
        await using var db = _db.CreateContext();
        var service = new BoardService(db, new SlaCalculator(db));
        var result = await service.GetTicketListAsync(new TicketListQuery { Search = ticketNumber });
        return result.Groups.SelectMany(g => g.Items).Any(i => i.TicketNumber == ticketNumber);
    }

    private async Task<(int Id, string Number)> CreateAsync(TicketStatus status, DateTime? closedAt, DateTime updatedAt)
    {
        var number = await CreateTicketAsync(status, closedAt, updatedAt);
        await using var db = _db.CreateContext();
        return (await db.Tickets.Where(t => t.TicketNumber == number).Select(t => t.Id).SingleAsync(), number);
    }

    [Fact]
    public async Task 기본_조회는_오래된_종료_티켓을_빼고_전체_보기는_포함한다()
    {
        var now = DateTime.UtcNow;
        var recent = await CreateAsync(TicketStatus.Closed, now.AddDays(-2), now.AddDays(-2));
        var old = await CreateAsync(TicketStatus.Closed, now.AddDays(-30), now.AddDays(-30));
        // ClosedAt이 없는 예전 데이터는 UpdatedAt으로 판단
        var legacyOld = await CreateAsync(TicketStatus.Closed, null, now.AddDays(-30));
        // 종료가 아니면 오래돼도 항상 보인다
        var oldOpen = await CreateAsync(TicketStatus.InProgress, null, now.AddDays(-30));

        Assert.True(await IsListedAsync(recent.Id, TicketStatus.Closed, includeAllClosed: false));
        Assert.True(await IsListedAsync(oldOpen.Id, TicketStatus.InProgress, includeAllClosed: false));
        Assert.False(await IsListedAsync(old.Id, TicketStatus.Closed, includeAllClosed: false));
        Assert.False(await IsListedAsync(legacyOld.Id, TicketStatus.Closed, includeAllClosed: false));

        Assert.True(await IsListedAsync(recent.Id, TicketStatus.Closed, includeAllClosed: true));
        Assert.True(await IsListedAsync(old.Id, TicketStatus.Closed, includeAllClosed: true));
        Assert.True(await IsListedAsync(legacyOld.Id, TicketStatus.Closed, includeAllClosed: true));
    }

    [Fact]
    public async Task 검색하면_오래된_종료_티켓도_나온다()
    {
        var now = DateTime.UtcNow;
        var old = await CreateAsync(TicketStatus.Closed, now.AddDays(-30), now.AddDays(-30));

        Assert.True(await IsFoundBySearchAsync(old.Number));
    }
}
