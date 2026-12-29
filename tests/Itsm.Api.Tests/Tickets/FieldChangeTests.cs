using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Tickets;

/// <summary>제목·시스템·카테고리·담당자 변경은 누가 무엇에서 무엇으로 바꿨는지 활동 내역에 남는다.</summary>
[Collection(SqlServerCollection.Name)]
public class FieldChangeTests
{
    private readonly SqlServerTestDatabase _db;

    public FieldChangeTests(SqlServerTestDatabase db) => _db = db;

    private static TicketService Service(AppDbContext db, int actor) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, actor));

    private static AddAssigneeRequest A(User user, bool primary = false) => new() { UserId = user.Id, IsPrimary = primary };

    private async Task<List<User>> UsersAsync()
    {
        await using var db = _db.CreateContext();
        return await db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
    }

    private async Task<TicketDetailDto> SaveAsync(int ticketId, int actor, UpdateTicketRequest request)
    {
        await using var db = _db.CreateContext();
        var result = await Service(db, actor).UpdateTicketAsync(ticketId, actor, request);
        Assert.True(result.Succeeded, result.Error);
        return result.Value!;
    }

    private static List<(TicketChangeField, string?, string?)> Changes(TicketDetailDto detail) =>
        detail.Timeline.Where(e => e.Kind == "FieldChange").Select(e => (e.Field!.Value, e.OldValue, e.NewValue)).ToList();

    [Fact]
    public async Task 제목_시스템_카테고리_변경이_이름으로_남는다()
    {
        var actor = (await UsersAsync())[1];
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using var db = _db.CreateContext();
        var systems = await db.TicketSystems.OrderBy(s => s.Id).Take(2).ToListAsync();
        var categories = await db.TicketCategories.OrderBy(c => c.Id).Take(2).ToListAsync();

        var detail = await SaveAsync(ticketId, actor.Id, new UpdateTicketRequest
        {
            Title = " 새 제목 ",
            SystemId = systems[1].Id,
            CategoryId = categories[1].Id,
        });

        Assert.Equal(
        [
            (TicketChangeField.Title, "동시성 테스트", "새 제목"),
            (TicketChangeField.System, systems[0].Name, systems[1].Name),
            (TicketChangeField.Category, categories[0].Name, categories[1].Name),
        ], Changes(detail));
        Assert.All(detail.Timeline.Where(e => e.Kind == "FieldChange"), e => Assert.Equal(actor.Name, e.ChangedByName));
    }

    [Fact]
    public async Task 담당자_추가_해제_대표_변경이_남는다()
    {
        var u = await UsersAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);

        // 첫 담당자가 자동으로 대표가 된 것은 따로 남기지 않는다.
        var detail = await SaveAsync(ticketId, u[0].Id, new UpdateTicketRequest { Assignees = [A(u[1]), A(u[2])] });
        Assert.Equal(
        [
            (TicketChangeField.AssigneeAdded, null, u[1].Name),
            (TicketChangeField.AssigneeAdded, null, u[2].Name),
        ], Changes(detail));

        detail = await SaveAsync(ticketId, u[0].Id, new UpdateTicketRequest { Assignees = [A(u[1]), A(u[2], primary: true)] });
        Assert.Equal([(TicketChangeField.PrimaryAssignee, u[1].Name, u[2].Name)], Changes(detail).Skip(2));

        detail = await SaveAsync(ticketId, u[0].Id, new UpdateTicketRequest { Assignees = [] });
        Assert.Equal(
        [
            (TicketChangeField.AssigneeRemoved, u[1].Name, null),
            (TicketChangeField.AssigneeRemoved, u[2].Name, null),
        ], Changes(detail).Skip(3).OrderBy(c => c.Item2 == u[1].Name ? 0 : 1));
    }

    [Fact]
    public async Task 일괄_담당자_지정도_남고_이미_담당자면_남지_않는다()
    {
        var u = await UsersAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);

        for (var i = 0; i < 2; i++)
        {
            await using var db = _db.CreateContext();
            var result = await new AssigneeService(db, Service(db, u[0].Id)).AddAssigneeAsync(ticketId, u[0].Id, A(u[1]));
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal([(TicketChangeField.AssigneeAdded, null, u[1].Name)], Changes(result.Value!));
        }
    }

    [Fact]
    public async Task 같은_값이거나_저장이_거부되면_남지_않는다()
    {
        var u = await UsersAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Received);

        var detail = await SaveAsync(ticketId, u[0].Id, new UpdateTicketRequest { Title = "동시성 테스트", Assignees = [] });
        Assert.Empty(Changes(detail));

        await using var db = _db.CreateContext();
        var rejected = await Service(db, u[0].Id).UpdateTicketAsync(ticketId, u[0].Id, new UpdateTicketRequest
        {
            Status = TicketStatus.Resolved, // 허용되지 않는 전이
            Title = "바뀌면 안 됨",
            Assignees = [A(u[1])],
        });
        Assert.False(rejected.Succeeded);
        Assert.False(await db.TicketFieldChanges.AnyAsync(c => c.TicketId == ticketId));
    }
}
