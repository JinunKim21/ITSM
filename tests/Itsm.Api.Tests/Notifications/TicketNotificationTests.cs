using Itsm.Api.Domain;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Tests.Notifications;

/// <summary>티켓 생성 알림 메일: 받는 사람(등록자·요청자·담당자·참조자, 중복 제거)과 내용. 실제 발송은 하지 않는다(가짜 대기열).</summary>
[Collection(SqlServerCollection.Name)]
public class TicketNotificationTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketNotificationTests(SqlServerTestDatabase db) => _db = db;

    private sealed class FakeQueue : IEmailQueue
    {
        public List<EmailMessage> Sent { get; } = [];
        public void Enqueue(EmailMessage message) => Sent.Add(message);
    }

    private static SmtpOptions Smtp => new() { Host = "smtp.test", FromAddress = "itsm@test" };

    private async Task<FakeQueue> RunAsync(int ticketId, int creatorId, NotificationOptions options, SmtpOptions? smtp = null)
    {
        var queue = new FakeQueue();
        await using var db = _db.CreateContext();
        var service = new TicketNotificationService(db, queue, Options.Create(options), Options.Create(smtp ?? Smtp),
            NullLogger<TicketNotificationService>.Instance);
        await service.TicketCreatedAsync(ticketId, creatorId);
        return queue;
    }

    /// <summary>요청자 = users[0](CreateTicketAsync 기본), 대표 담당자 users[1], 담당자 users[2], 참조자 users[3].</summary>
    private async Task<(int TicketId, List<User> Users)> CreateTicketWithPeopleAsync(string title = "VPN 접속 불가")
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Received);
        await using var db = _db.CreateContext();
        var users = await db.Users.OrderBy(u => u.Id).ToListAsync();
        var ticket = await db.Tickets.SingleAsync(t => t.Id == ticketId);
        ticket.Title = title;
        ticket.Priority = TicketPriority.Urgent;
        ticket.Description = "어제부터 VPN이 안 됩니다.\n<script>alert(1)</script>";
        var now = DateTime.UtcNow;
        db.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = users[1].Id, IsPrimary = true, AssignedAt = now });
        db.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = users[2].Id, IsPrimary = false, AssignedAt = now.AddSeconds(1) });
        db.TicketObservers.Add(new TicketObserver { TicketId = ticketId, UserId = users[3].Id, AddedAt = now });
        await db.SaveChangesAsync();
        return (ticketId, users);
    }

    [Fact]
    public async Task 꺼져_있거나_SMTP_설정이_없으면_아무것도_보내지_않는다()
    {
        var (ticketId, users) = await CreateTicketWithPeopleAsync();

        Assert.Empty((await RunAsync(ticketId, users[0].Id, new NotificationOptions())).Sent);
        var on = new NotificationOptions { Email = { Enabled = true } };
        Assert.Empty((await RunAsync(ticketId, users[0].Id, on, new SmtpOptions { Host = "smtp.test" })).Sent); // 보내는 주소 없음
    }

    [Fact]
    public async Task 등록자_요청자_담당자_참조자에게_한_통씩_역할과_함께_보낸다()
    {
        var (ticketId, users) = await CreateTicketWithPeopleAsync();
        // 등록자 = 요청자(users[0]) → 한 통으로 합쳐진다. users[4]가 등록자인 경우는 아래에서.
        var sent = (await RunAsync(ticketId, users[0].Id, new NotificationOptions { BaseUrl = "https://itsm.test/", Email = { Enabled = true } })).Sent;

        Assert.Equal([users[0].Email, users[1].Email, users[2].Email, users[3].Email], sent.Select(m => m.ToAddress));
        Assert.Contains("요청자·등록자", sent[0].TextBody);
        Assert.Contains("대표 담당자", sent[1].TextBody);
        Assert.Contains("이 티켓의 담당자입니다", sent[2].TextBody);
        Assert.Contains("참조자입니다", sent[3].TextBody);

        var mail = sent[1];
        Assert.StartsWith("[ITSM] [긴급] 새 티켓 접수 · ", mail.Subject);
        Assert.Contains("VPN 접속 불가", mail.Subject);
        Assert.Contains($"https://itsm.test/tickets/{ticketId}", mail.HtmlBody);
        Assert.DoesNotContain("<script>", mail.HtmlBody); // 사용자 입력은 HTML 인코딩
        Assert.Contains("&lt;script&gt;", mail.HtmlBody);

        // 등록자가 따로 있으면(대리 접수) 그 사람도 받는다
        var proxy = (await RunAsync(ticketId, users[4].Id, new NotificationOptions { Email = { Enabled = true } })).Sent;
        Assert.Equal(5, proxy.Count);
        Assert.Equal(users[4].Email, proxy[^1].ToAddress);
        Assert.DoesNotContain("tickets/", proxy[0].HtmlBody); // BaseUrl이 없으면 링크 없음
    }

    [Fact]
    public async Task 접수_시각은_받는_사람_시간대로_오프셋과_함께_쓴다()
    {
        var (ticketId, users) = await CreateTicketWithPeopleAsync();
        await using (var db = _db.CreateContext())
        {
            var assignee = await db.Users.SingleAsync(u => u.Id == users[1].Id);
            assignee.TimeZone = "America/New_York";       // 미국 법인 담당자
            var observer = await db.Users.SingleAsync(u => u.Id == users[3].Id);
            observer.TimeZone = "Not/AZone";              // 알 수 없는 값 → 기본 시간대
            await db.SaveChangesAsync();
        }
        DateTime createdUtc;
        await using (var db = _db.CreateContext())
            createdUtc = DateTime.SpecifyKind((await db.Tickets.SingleAsync(t => t.Id == ticketId)).CreatedAt, DateTimeKind.Utc);

        var sent = (await RunAsync(ticketId, users[0].Id, new NotificationOptions { Email = { Enabled = true } })).Sent;

        string Expected(string tzId)
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            var local = TimeZoneInfo.ConvertTimeFromUtc(createdUtc, tz);
            var hours = (int)tz.GetUtcOffset(createdUtc).TotalHours;
            return $"접수 시각: {local:yyyy-MM-dd HH:mm} (GMT{(hours < 0 ? "-" : "+")}{Math.Abs(hours)})";
        }
        Assert.Contains(Expected("America/New_York"), sent[1].TextBody);
        Assert.Contains(Expected("Asia/Seoul"), sent[0].TextBody); // 시간대 없음 → 기본(한국)
        Assert.Contains(Expected("Asia/Seoul"), sent[3].TextBody); // 잘못된 값 → 기본(한국)
    }

    [Fact]
    public async Task 메일_언어는_받는_사람의_언어를_따른다()
    {
        var (ticketId, users) = await CreateTicketWithPeopleAsync();
        await using (var db = _db.CreateContext())
        {
            (await db.Users.SingleAsync(u => u.Id == users[1].Id)).Locale = "en"; // 미국 법인 대표 담당자
            (await db.Users.SingleAsync(u => u.Id == users[0].Id)).Locale = "ko";
            (await db.Users.SingleAsync(u => u.Id == users[3].Id)).Locale = null; // 한 번도 접속 안 함 → 한국어
            await db.SaveChangesAsync();
        }

        var sent = (await RunAsync(ticketId, users[4].Id, new NotificationOptions { BaseUrl = "https://itsm.test", Email = { Enabled = true } })).Sent;
        var en = sent.Single(m => m.ToAddress == users[1].Email);

        Assert.StartsWith("[ITSM] [Urgent] New ticket · ", en.Subject);
        Assert.Contains("VPN 접속 불가", en.Subject);                         // 사람이 쓴 제목은 그대로
        Assert.Contains("you are receiving this as the primary assignee of this ticket", en.TextBody);
        Assert.Contains("Priority: Urgent", en.TextBody);
        Assert.Contains($"Assignees: {users[1].Name} (primary), {users[2].Name}", en.TextBody);
        Assert.Contains($"Created by: {users[4].Name}", en.TextBody);
        Assert.Contains("Open ticket", en.HtmlBody);
        Assert.DoesNotContain("요청 내용", en.TextBody);

        Assert.StartsWith("[ITSM] [긴급] 새 티켓 접수 · ", sent.Single(m => m.ToAddress == users[0].Email).Subject);
        Assert.Contains("참조자입니다", sent.Single(m => m.ToAddress == users[3].Email).TextBody);
    }

    [Theory]
    [InlineData("Asia/Seoul", "GMT+9")]
    [InlineData("Asia/Kolkata", "GMT+5:30")]
    [InlineData("UTC", "GMT")]
    public void 오프셋_표시(string tzId, string expected)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
        Assert.Equal(expected, Itsm.Api.Shared.TimeZones.OffsetLabel(tz, new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void 미국_동부는_서머타임에_따라_오프셋이_바뀐다()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        Assert.Equal("GMT-5", Itsm.Api.Shared.TimeZones.OffsetLabel(tz, new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("GMT-4", Itsm.Api.Shared.TimeZones.OffsetLabel(tz, new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task RedirectTo가_있으면_모든_메일을_그_주소로만_보낸다()
    {
        var (ticketId, users) = await CreateTicketWithPeopleAsync();
        var sent = (await RunAsync(ticketId, users[0].Id,
            new NotificationOptions { Email = { Enabled = true, RedirectTo = "tester@test" } })).Sent;

        Assert.Equal(4, sent.Count);
        Assert.All(sent, m => Assert.Equal("tester@test", m.ToAddress));
        Assert.Contains($"원래 받는 사람: {users[1].Name} <{users[1].Email}>", sent[1].TextBody);
        Assert.StartsWith($"[TEST → {users[1].Name}]", sent[1].Subject);
    }
}
