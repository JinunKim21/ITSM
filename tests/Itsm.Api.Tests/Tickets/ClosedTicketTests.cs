using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Comments;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.StatusWorkflow;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Tickets;

/// <summary>종료된 티켓은 읽기 전용: 수정·댓글·첨부·담당자 추가가 모두 거부되고 티켓은 그대로다.</summary>
[Collection(SqlServerCollection.Name)]
public class ClosedTicketTests
{
    private readonly SqlServerTestDatabase _db;

    public ClosedTicketTests(SqlServerTestDatabase db) => _db = db;

    private static TicketService Tickets(AppDbContext db, int actor) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, actor));

    private static void AssertClosed<T>(ServiceResult<T> result)
    {
        Assert.False(result.Succeeded);
        Assert.Equal(Messages.TicketClosed, result.Error);
        Assert.Equal(ServiceErrorType.BadRequest, result.ErrorType);
    }

    private async Task<byte[]> VersionAsync(int ticketId)
    {
        await using var db = _db.CreateContext();
        return await db.Tickets.Where(t => t.Id == ticketId).Select(t => t.RowVersion).SingleAsync();
    }

    [Fact]
    public async Task 종료된_티켓은_수정할_수_없다()
    {
        var actor = await _db.AnyUserIdAsync();
        var id = await _db.CreateTicketAsync(TicketStatus.Closed);
        var before = await VersionAsync(id);

        UpdateTicketRequest[] requests =
        [
            new() { Title = "바꾼 제목" },
            new() { Assignees = [new AddAssigneeRequest { UserId = actor }] },
            new() { Status = TicketStatus.Reopened, StatusReason = "재발" }
        ];
        foreach (var request in requests)
        {
            await using var db = _db.CreateContext();
            AssertClosed(await Tickets(db, actor).UpdateTicketAsync(id, actor, request));
        }

        await using (var db = _db.CreateContext())
            AssertClosed(await new AssigneeService(db, Tickets(db, actor))
                .AddAssigneeAsync(id, actor, new AddAssigneeRequest { UserId = actor }));

        // 상태를 그대로 보내고 지연 사유만 지우는 요청도 거부한다(전엔 최근 변경 시각이 바뀌었음).
        await using (var db = _db.CreateContext())
            AssertClosed(await new StatusWorkflowService(db, Tickets(db, actor)).UpdateStatusAsync(id, actor,
                new UpdateTicketStatusRequest { Status = TicketStatus.Closed, UpdatePingPongReason = true }));

        Assert.Equal(before, await VersionAsync(id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task 종료된_티켓에는_담당자도_댓글을_쓸_수_없다(bool isInternal)
    {
        var actor = await _db.AnyUserIdAsync();
        var id = await _db.CreateTicketAsync(TicketStatus.Closed);
        await using var db = _db.CreateContext();
        db.TicketAssignees.Add(new TicketAssignee { TicketId = id, UserId = actor, IsPrimary = true, AssignedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        AssertClosed(await new CommentService(db).AddCommentAsync(id, actor,
            new CreateCommentRequest { Body = "댓글", IsInternal = isInternal }));
        Assert.False(await db.TicketComments.AnyAsync(c => c.TicketId == id));
    }

    [Fact]
    public async Task 종료되면_첨부_링크를_추가하거나_삭제할_수_없고_조회는_된다()
    {
        var actor = await _db.AnyUserIdAsync();
        var id = await _db.CreateTicketAsync(TicketStatus.Resolved);
        var request = new AddAttachmentRequest { Url = "https://contoso.sharepoint.com/sites/it/Docs/a.xlsx" };

        await using var db = _db.CreateContext();
        var service = new AttachmentService(db, Tickets(db, actor));
        var added = await service.AddAsync(id, actor, request);
        Assert.True(added.Succeeded, added.Error);
        var attachment = Assert.Single(added.Value!.Attachments);
        Assert.True(attachment.CanDelete);

        // 종료하면서 제목을 함께 고치는 저장은 된다(저장 전에는 아직 종료가 아니므로).
        var closed = await Tickets(db, actor).UpdateTicketAsync(id, actor,
            new UpdateTicketRequest { Status = TicketStatus.Closed, Title = "종료하며 정리" });
        Assert.True(closed.Succeeded, closed.Error);

        AssertClosed(await service.AddAsync(id, actor, request));
        AssertClosed(await service.DeleteAsync(id, attachment.Id, await db.Users.SingleAsync(u => u.Id == actor)));

        var detail = (await Tickets(db, actor).GetTicketDetailAsync(id))!;
        Assert.Equal("종료하며 정리", detail.Title);
        Assert.False(Assert.Single(detail.Attachments).CanDelete);
    }
}
