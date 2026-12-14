using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Comments;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Comments;

/// <summary>
/// 내부 메모 = 그 티켓 담당자들끼리의 대화. 담당자만 보고 쓰며, 요청자·참조자·그 외 사용자에게는 보이지 않는다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class InternalNoteAccessTests
{
    private readonly SqlServerTestDatabase _db;

    public InternalNoteAccessTests(SqlServerTestDatabase db) => _db = db;

    private record Fixture(int TicketId, int Requester, int Assignee, int Observer, int Outsider);

    /// <summary>요청자·담당자·참조자·무관한 사용자가 모두 다른 티켓 + 공개 댓글 1개, 내부 메모 1개.</summary>
    private async Task<Fixture> CreateFixtureAsync()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using var db = _db.CreateContext();
        var ticket = await db.Tickets.SingleAsync(t => t.Id == ticketId);
        var others = await db.Users.Where(u => u.Id != ticket.RequesterId).OrderBy(u => u.Id).Select(u => u.Id).Take(3).ToListAsync();
        var (assignee, observer, outsider) = (others[0], others[1], others[2]);

        var now = DateTime.UtcNow;
        db.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = assignee, IsPrimary = true, AssignedAt = now });
        db.TicketObservers.Add(new TicketObserver { TicketId = ticketId, UserId = observer, AddedAt = now });
        db.TicketComments.Add(new TicketComment { TicketId = ticketId, AuthorId = ticket.RequesterId, Body = "공개", IsInternal = false, CreatedAt = now });
        db.TicketComments.Add(new TicketComment { TicketId = ticketId, AuthorId = assignee, Body = "내부", IsInternal = true, CreatedAt = now });
        await db.SaveChangesAsync();

        return new Fixture(ticketId, ticket.RequesterId, assignee, observer, outsider);
    }

    private static TicketService Tickets(AppDbContext db, int? viewer) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, viewer));

    private static List<string?> CommentBodies(TicketDetailDto detail) =>
        detail.Timeline.Where(e => e.Kind == "Comment").Select(e => e.Body).ToList();

    [Fact]
    public async Task 담당자는_상세에서_내부_메모를_본다()
    {
        var f = await CreateFixtureAsync();
        await using var db = _db.CreateContext();

        var detail = await Tickets(db, f.Assignee).GetTicketDetailAsync(f.TicketId);

        Assert.True(detail!.CanViewInternalNotes);
        Assert.Equal(["공개", "내부"], CommentBodies(detail).Order());
    }

    [Fact]
    public async Task 요청자_참조자_무관한_사용자_비로그인은_내부_메모를_못_본다()
    {
        var f = await CreateFixtureAsync();
        foreach (int? viewer in new int?[] { f.Requester, f.Observer, f.Outsider, null })
        {
            await using var db = _db.CreateContext();
            var detail = await Tickets(db, viewer).GetTicketDetailAsync(f.TicketId);

            Assert.False(detail!.CanViewInternalNotes);
            Assert.Equal(["공개"], CommentBodies(detail));

            var comments = await new CommentService(db).GetCommentsAsync(f.TicketId, viewer);
            Assert.Equal(["공개"], comments!.Select(c => c.Body));
        }
    }

    [Fact]
    public async Task 담당자에서_빠지면_내부_메모가_안_보이고_새로_지정되면_이전_것까지_보인다()
    {
        var f = await CreateFixtureAsync();
        await using (var db = _db.CreateContext())
        {
            db.TicketAssignees.Add(new TicketAssignee { TicketId = f.TicketId, UserId = f.Outsider, AssignedAt = DateTime.UtcNow });
            db.TicketAssignees.Remove(await db.TicketAssignees.SingleAsync(a => a.TicketId == f.TicketId && a.UserId == f.Assignee));
            await db.SaveChangesAsync();
        }

        await using var verify = _db.CreateContext();
        Assert.False((await Tickets(verify, f.Assignee).GetTicketDetailAsync(f.TicketId))!.CanViewInternalNotes);
        var newcomer = await Tickets(verify, f.Outsider).GetTicketDetailAsync(f.TicketId);
        Assert.Contains("내부", CommentBodies(newcomer!));
    }

    [Fact]
    public async Task 담당자가_아니면_내부_메모를_쓸_수_없다()
    {
        var f = await CreateFixtureAsync();
        await using var db = _db.CreateContext();

        var result = await new CommentService(db).AddCommentAsync(f.TicketId, f.Observer,
            new CreateCommentRequest { Body = "몰래", IsInternal = true });

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, result.ErrorType);
    }

    [Fact]
    public async Task 내부_메모에서_담당자가_아닌_사람은_멘션할_수_없다()
    {
        var f = await CreateFixtureAsync();
        await using var db = _db.CreateContext();
        var service = new CommentService(db);

        var rejected = await service.AddCommentAsync(f.TicketId, f.Assignee,
            new CreateCommentRequest { Body = "확인 부탁", IsInternal = true, MentionedUserIds = [f.Observer] });
        Assert.False(rejected.Succeeded);
        Assert.Equal(ServiceErrorType.BadRequest, rejected.ErrorType);

        var ok = await service.AddCommentAsync(f.TicketId, f.Assignee,
            new CreateCommentRequest { Body = "확인 부탁", IsInternal = true, MentionedUserIds = [f.Assignee] });
        Assert.True(ok.Succeeded);
    }

    [Fact]
    public async Task 공개_댓글은_누구나_쓸_수_있다()
    {
        var f = await CreateFixtureAsync();
        await using var db = _db.CreateContext();

        var result = await new CommentService(db).AddCommentAsync(f.TicketId, f.Observer,
            new CreateCommentRequest { Body = "공개 문의", IsInternal = false, MentionedUserIds = [f.Outsider] });

        Assert.True(result.Succeeded);
    }
}
