using Itsm.Api.Features.Board;
using Itsm.Api.Domain;
using Itsm.Api.Features.Sla;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Board;

/// <summary>"내 요청" 탭 — requesterId 쿼리 파라미터는 그 사용자가 요청자인 티켓만 준다(담당자인 티켓은 아님).</summary>
[Collection(SqlServerCollection.Name)]
public class RequesterFilterTests
{
    private readonly SqlServerTestDatabase _db;

    public RequesterFilterTests(SqlServerTestDatabase db) => _db = db;

    [Fact]
    public async Task 요청자인_티켓만_나온다()
    {
        var requestedId = await _db.CreateTicketAsync(TicketStatus.Received);
        var assignedOnlyId = await _db.CreateTicketAsync(TicketStatus.Received);

        await using var db = _db.CreateContext();
        var me = new User { Name = "요청자 필터", Email = $"{Guid.NewGuid():N}@example.invalid", Department = "" };
        db.Users.Add(me);
        await db.SaveChangesAsync();
        (await db.Tickets.SingleAsync(t => t.Id == requestedId)).RequesterId = me.Id;
        db.TicketAssignees.Add(new TicketAssignee
        {
            TicketId = assignedOnlyId, UserId = me.Id, IsPrimary = true, AssignedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        Assert.True(new TicketListQueryParams { RequesterId = me.Id }.TryBuild(out var query, out _));
        var result = await new BoardService(db, new SlaCalculator(db)).GetTicketListAsync(query);

        var item = Assert.Single(result.Groups.SelectMany(g => g.Items));
        Assert.Equal(requestedId, item.Id);
    }

    [Fact]
    public async Task 종료_전부_보기면_오래된_종료_티켓도_요청자_것만_나온다()
    {
        var myOldClosedId = await _db.CreateTicketAsync(TicketStatus.Closed);
        var othersOldClosedId = await _db.CreateTicketAsync(TicketStatus.Closed);

        await using var db = _db.CreateContext();
        var me = new User { Name = "요청자 종료", Email = $"{Guid.NewGuid():N}@example.invalid", Department = "" };
        db.Users.Add(me);
        await db.SaveChangesAsync();
        var mine = await db.Tickets.SingleAsync(t => t.Id == myOldClosedId);
        mine.RequesterId = me.Id;
        mine.ClosedAt = DateTime.UtcNow.AddDays(-400);
        (await db.Tickets.SingleAsync(t => t.Id == othersOldClosedId)).ClosedAt = DateTime.UtcNow.AddDays(-400);
        await db.SaveChangesAsync();

        // "내 요청" 탭이 보내는 조건
        Assert.True(new TicketListQueryParams { RequesterId = me.Id, IncludeAllClosed = true }.TryBuild(out var query, out _));
        var result = await new BoardService(db, new SlaCalculator(db)).GetTicketListAsync(query);

        var item = Assert.Single(result.Groups.SelectMany(g => g.Items));
        Assert.Equal(myOldClosedId, item.Id);
    }
}
