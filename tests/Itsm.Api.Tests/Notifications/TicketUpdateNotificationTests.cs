using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Comments;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.StatusWorkflow;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared.Auth;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Tests.Notifications;

/// <summary>생성 이후의 알림 메일(담당자 지정·해결·재오픈·댓글·멘션). 컨트롤러부터 가짜 대기열까지 확인한다.</summary>
[Collection(SqlServerCollection.Name)]
public class TicketUpdateNotificationTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketUpdateNotificationTests(SqlServerTestDatabase db) => _db = db;

    private sealed class FakeQueue : IEmailQueue
    {
        public List<EmailMessage> Sent { get; } = [];
        public void Enqueue(EmailMessage message) => Sent.Add(message);
    }

    /// <summary>actor로 로그인한 상태에서 컨트롤러를 한 번 부르고, 대기열에 들어간 메일을 돌려준다.</summary>
    private async Task<List<EmailMessage>> RunAsync(User actor, Func<AppDbContext, ITicketNotificationService, ControllerContext, Task<IActionResult?>> call)
    {
        await using var db = _db.CreateContext();
        var queue = new FakeQueue();
        var notifications = new TicketNotificationService(db, queue,
            Options.Create(new NotificationOptions { BaseUrl = "https://itsm.test", Email = { Enabled = true } }),
            Options.Create(new SmtpOptions { Host = "smtp.test", FromAddress = "itsm@test" }),
            NullLogger<TicketNotificationService>.Instance);
        var context = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection()
                    .AddSingleton<ICurrentUser>(new FixedCurrentUser(db, actor.Id)).BuildServiceProvider()
            }
        };
        var result = Assert.IsAssignableFrom<ObjectResult>(await call(db, notifications, context));
        Assert.InRange(result.StatusCode ?? 200, 200, 299);
        return queue.Sent;
    }

    private static TicketService Tickets(AppDbContext db, User actor) => new(db, new SlaCalculator(db), new FixedCurrentUser(db, actor.Id));

    private Task<List<EmailMessage>> SaveAsync(int id, User actor, UpdateTicketRequest request) =>
        RunAsync(actor, async (db, n, c) =>
            (await new TicketsController(Tickets(db, actor), n) { ControllerContext = c }.UpdateTicket(id, request, default)).Result);

    private Task<List<EmailMessage>> CommentAsync(int id, User actor, CreateCommentRequest request) =>
        RunAsync(actor, async (db, n, c) =>
            (await new CommentsController(new CommentService(db), n) { ControllerContext = c }.AddComment(id, request, default)).Result);

    private Task<List<EmailMessage>> BulkAssignAsync(int id, User actor, User assignee) =>
        RunAsync(actor, async (db, n, c) =>
            (await new AssigneesController(new AssigneeService(db, Tickets(db, actor)), n) { ControllerContext = c }
                .AddAssignee(id, new AddAssigneeRequest { UserId = assignee.Id }, default)).Result);

    private Task<List<EmailMessage>> BulkStatusAsync(int id, User actor, TicketStatus status, string? reason = null) =>
        RunAsync(actor, async (db, n, c) =>
            (await new StatusController(new StatusWorkflowService(db, Tickets(db, actor)), n) { ControllerContext = c }
                .UpdateStatus(id, new UpdateTicketStatusRequest { Status = status, Reason = reason }, default)).Result);

    /// <summary>요청자 u[0], 대표 담당자 u[1], 담당자 u[2], 참조자 u[3], 관계없는 사람 u[4]. 언어는 모두 기본(한국어).</summary>
    private async Task<(int Id, List<User> U)> ArrangeAsync(TicketStatus status)
    {
        var id = await _db.CreateTicketAsync(status, status == TicketStatus.Resolved ? DateTime.UtcNow : null);
        await using var db = _db.CreateContext();
        var u = await db.Users.OrderBy(x => x.Id).Take(5).ToListAsync();
        foreach (var user in u) user.Locale = null;
        var now = DateTime.UtcNow;
        db.TicketAssignees.Add(new TicketAssignee { TicketId = id, UserId = u[1].Id, IsPrimary = true, AssignedAt = now });
        db.TicketAssignees.Add(new TicketAssignee { TicketId = id, UserId = u[2].Id, AssignedAt = now.AddSeconds(1) });
        db.TicketObservers.Add(new TicketObserver { TicketId = id, UserId = u[3].Id, AddedAt = now });
        await db.SaveChangesAsync();
        return (id, u);
    }

    private static void AssertTo(IEnumerable<EmailMessage> sent, params User[] expected) =>
        Assert.Equal(expected.Select(e => e.Email).Order(), sent.Select(m => m.ToAddress).Order());

    private static AddAssigneeRequest A(User u) => new() { UserId = u.Id };

    [Fact]
    public async Task 담당자_지정은_새로_지정된_사람에게만_보낸다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);

        var sent = await SaveAsync(id, u[1], new UpdateTicketRequest { Assignees = [A(u[1]), A(u[2]), A(u[4])] });

        AssertTo(sent, u[4]);
        Assert.StartsWith("[ITSM] 담당자 지정 · ", sent[0].Subject);
        Assert.Contains($"{u[1].Name}님이 {u[4].Name}님을 이 티켓의 담당자로 지정했습니다.", sent[0].TextBody);
        Assert.Contains($"https://itsm.test/tickets/{id}", sent[0].HtmlBody);
    }

    [Fact]
    public async Task 게시판_일괄_지정도_알리고_본인이나_이미_담당자면_보내지_않는다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);

        Assert.Empty(await BulkAssignAsync(id, u[1], u[2]));    // 이미 담당자
        AssertTo(await BulkAssignAsync(id, u[1], u[4]), u[4]);
        Assert.Empty(await BulkAssignAsync(id, u[3], u[3]));    // 스스로 담당자가 됨
    }

    [Fact]
    public async Task 해결과_재오픈은_바꾼_사람을_뺀_요청자_담당자_참조자에게_보낸다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);

        var resolved = await SaveAsync(id, u[1], new UpdateTicketRequest { Status = TicketStatus.Resolved });
        AssertTo(resolved, u[0], u[2], u[3]);
        Assert.All(resolved, m => Assert.StartsWith("[ITSM] 해결됨 · ", m.Subject));

        var reopened = await BulkStatusAsync(id, u[0], TicketStatus.Reopened, "<b>또</b> 안 됩니다");
        AssertTo(reopened, u[1], u[2], u[3]);
        Assert.All(reopened, m =>
        {
            Assert.StartsWith("[ITSM] 재오픈 · ", m.Subject);
            Assert.Contains("<b>또</b> 안 됩니다", m.TextBody);
            Assert.DoesNotContain("<b>또</b>", m.HtmlBody); // 사용자 입력은 HTML 인코딩
        });
    }

    [Fact]
    public async Task 한_번의_저장은_한_사람에게_한_통이다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.Resolved);

        var sent = await SaveAsync(id, u[0], new UpdateTicketRequest
        {
            Status = TicketStatus.Reopened, StatusReason = "재발", Assignees = [A(u[1]), A(u[2]), A(u[4])]
        });

        AssertTo(sent, u[1], u[2], u[3], u[4]);
        var toNew = sent.Single(m => m.ToAddress == u[4].Email);
        Assert.StartsWith("[ITSM] 담당자 지정 · ", toNew.Subject);
        Assert.Contains("티켓 상태를 재오픈(으)로 바꿨습니다.", toNew.TextBody);
    }

    [Fact]
    public async Task 그_밖의_변경은_알리지_않는다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.Received);

        Assert.Empty(await SaveAsync(id, u[1], new UpdateTicketRequest { Status = TicketStatus.InProgress }));
        Assert.Empty(await SaveAsync(id, u[1], new UpdateTicketRequest { Title = "제목만 변경" }));
        Assert.Empty(await SaveAsync(id, u[1], new UpdateTicketRequest { Assignees = [A(u[2])] })); // 해제
        Assert.Empty(await SaveAsync(id, u[1], new UpdateTicketRequest()));
    }

    [Fact]
    public async Task 공개_댓글은_관련자와_멘션된_사람에게_한_통씩_보낸다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);

        var sent = await CommentAsync(id, u[1], new CreateCommentRequest
        {
            Body = "확인 부탁드립니다", MentionedUserIds = [u[0].Id, u[4].Id, u[1].Id] // 자기 자신 멘션은 무시
        });

        AssertTo(sent, u[0], u[2], u[3], u[4]);
        string Subject(User x) => sent.Single(m => m.ToAddress == x.Email).Subject;
        Assert.StartsWith("[ITSM] 멘션 · ", Subject(u[0]));
        Assert.StartsWith("[ITSM] 멘션 · ", Subject(u[4]));
        Assert.StartsWith("[ITSM] 새 댓글 · ", Subject(u[2]));
        Assert.All(sent, m => Assert.Contains("확인 부탁드립니다", m.TextBody));
    }

    [Fact]
    public async Task 내부_메모는_담당자에게만_보낸다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);

        AssertTo(await CommentAsync(id, u[1], new CreateCommentRequest { Body = "내부용", IsInternal = true }), u[2]);

        var mention = await CommentAsync(id, u[2], new CreateCommentRequest { Body = "내부용", IsInternal = true, MentionedUserIds = [u[1].Id] });
        AssertTo(mention, u[1]);
        Assert.StartsWith("[ITSM] 멘션 · ", mention[0].Subject);
    }

    [Fact]
    public async Task 메일_언어는_받는_사람을_따른다()
    {
        var (id, u) = await ArrangeAsync(TicketStatus.InProgress);
        await using (var db = _db.CreateContext())
        {
            (await db.Users.SingleAsync(x => x.Id == u[0].Id)).Locale = "en";
            await db.SaveChangesAsync();
        }

        var comment = (await CommentAsync(id, u[1], new CreateCommentRequest { Body = "hi" })).Single(m => m.ToAddress == u[0].Email);
        Assert.StartsWith("[ITSM] New comment · ", comment.Subject);
        Assert.Contains($"{u[1].Name} added a comment to this ticket.", comment.TextBody);

        var resolved = (await SaveAsync(id, u[1], new UpdateTicketRequest { Status = TicketStatus.Resolved })).Single(m => m.ToAddress == u[0].Email);
        Assert.Contains("changed the ticket status to Resolved.", resolved.TextBody);
        Assert.Contains("Status: Resolved", resolved.TextBody);
    }
}
