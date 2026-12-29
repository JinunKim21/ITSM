using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Assignees;

/// <summary>
/// POST /api/tickets/{id}/assignees(게시판 일괄 지정이 IsPrimary=false로 부름): 추가가 대표를 빼앗거나 대표 없는 티켓을 만들지 않는다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class AddAssigneeTests
{
    private readonly SqlServerTestDatabase _db;

    public AddAssigneeTests(SqlServerTestDatabase db) => _db = db;

    private async Task<List<TicketAssignee>> AddAsync(int ticketId, int userId, bool isPrimary)
    {
        await using var db = _db.CreateContext();
        var tickets = new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, null));
        var result = await new AssigneeService(db, tickets).AddAssigneeAsync(ticketId, await _db.AnyUserIdAsync(), new AddAssigneeRequest { UserId = userId, IsPrimary = isPrimary });
        Assert.True(result.Succeeded, result.Error);
        return await db.TicketAssignees.AsNoTracking().Where(a => a.TicketId == ticketId).ToListAsync();
    }

    [Fact]
    public async Task 담당자가_없던_티켓의_첫_담당자는_대표가_된다()
    {
        var users = await _db.CreateContext().Users.OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);

        var rows = await AddAsync(ticketId, users[1], isPrimary: false);

        Assert.True(Assert.Single(rows).IsPrimary);
    }

    [Fact]
    public async Task 이미_대표인_사람을_다시_추가해도_대표가_유지된다()
    {
        var users = await _db.CreateContext().Users.OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await AddAsync(ticketId, users[1], isPrimary: true);
        await AddAsync(ticketId, users[2], isPrimary: false);

        var rows = await AddAsync(ticketId, users[1], isPrimary: false);

        Assert.Equal(users[1], rows.Single(a => a.IsPrimary).UserId);
        Assert.Equal(2, rows.Count);
    }
}
