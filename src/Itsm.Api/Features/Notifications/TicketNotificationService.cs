using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Comments;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// 티켓 알림 메일. 어떤 경우든 한 사람에게 한 통이다.
/// - 생성: 등록자·요청자·담당자·참조자 전원(만든 본인 포함 — 접수 확인용)
/// - 담당자 지정: 새로 지정된 사람 / 해결됨·재오픈: 요청자·담당자·참조자
/// - 공개 댓글: 요청자·담당자·참조자 + 멘션된 사람 / 내부 메모: 담당자만
/// 생성을 뺀 나머지는 그 일을 한 본인에게는 보내지 않는다.
/// 알림 수단은 메일뿐이다 — Teams 알림은 하지 않기로 했다(CLAUDE.md "Teams 알림 — 하지 않는다").
/// 알림 실패가 업무(티켓 저장)를 막지 않도록 여기서는 예외를 밖으로 던지지 않는다.
/// </summary>
public interface ITicketNotificationService
{
    /// <param name="createdById">등록자 = 티켓을 만든 로그인 사용자.</param>
    Task TicketCreatedAsync(int ticketId, int createdById, CancellationToken ct = default);

    /// <summary>저장 1번의 변경(담당자 지정·해결됨·재오픈)을 알린다. 그 외 변경만 있으면 아무것도 보내지 않는다.</summary>
    /// <param name="actorId">바꾼 사람 = 로그인 사용자.</param>
    Task TicketChangedAsync(int ticketId, int actorId, TicketChanges changes, CancellationToken ct = default);

    /// <summary>새 댓글·내부 메모·멘션을 알린다.</summary>
    Task CommentAddedAsync(int commentId, CancellationToken ct = default);
}

public class TicketNotificationService : ITicketNotificationService
{
    private readonly AppDbContext _db;
    private readonly IEmailQueue _queue;
    private readonly NotificationOptions _options;
    private readonly SmtpOptions _smtp;
    private readonly ILogger<TicketNotificationService> _logger;

    public TicketNotificationService(AppDbContext db, IEmailQueue queue, IOptions<NotificationOptions> options,
        IOptions<SmtpOptions> smtp, ILogger<TicketNotificationService> logger)
    {
        _db = db;
        _queue = queue;
        _options = options.Value;
        _smtp = smtp.Value;
        _logger = logger;
    }

    public async Task TicketCreatedAsync(int ticketId, int createdById, CancellationToken ct = default)
    {
        if (!CanSend()) return;

        try
        {
            var ticket = await LoadTicketAsync(ticketId, ct);
            if (ticket == null) return;

            var creator = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == createdById, ct);

            var content = new TicketCreatedContent(ticket, creator, _options.BaseUrl, _options.TimeZone);
            foreach (var recipient in Recipients(ticket, creator))
                _queue.Enqueue(Address(content.Build(recipient)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "티켓 {TicketId} 생성 알림 메일을 만들지 못했습니다.", ticketId);
        }
    }

    public async Task TicketChangedAsync(int ticketId, int actorId, TicketChanges changes, CancellationToken ct = default)
    {
        // 확인중·처리중·종료 전이는 알리지 않는다(메일이 너무 많아지지 않게).
        var status = changes.NewStatus is TicketStatus.Resolved or TicketStatus.Reopened ? changes.NewStatus : null;
        if (status == null && changes.AddedAssigneeIds.Count == 0) return;
        if (!CanSend()) return;

        try
        {
            var ticket = await LoadTicketAsync(ticketId, ct);
            if (ticket == null) return;

            var actor = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == actorId, ct);
            var content = new TicketUpdatedContent(ticket, actor, _options.BaseUrl);
            foreach (var recipient in Recipients(ticket, creator: null).Where(r => r.UserId != actorId))
            {
                var newlyAssigned = changes.AddedAssigneeIds.Contains(recipient.UserId);
                if (newlyAssigned || status != null)
                    _queue.Enqueue(Address(content.BuildChange(recipient, newlyAssigned, status, changes.StatusReason)));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "티켓 {TicketId} 변경 알림 메일을 만들지 못했습니다.", ticketId);
        }
    }

    public async Task CommentAddedAsync(int commentId, CancellationToken ct = default)
    {
        if (!CanSend()) return;

        try
        {
            var comment = await _db.TicketComments.AsNoTracking()
                .Include(c => c.Author)
                .Include(c => c.Mentions).ThenInclude(m => m.MentionedUser)
                .FirstOrDefaultAsync(c => c.Id == commentId, ct);
            if (comment == null) return;
            var ticket = await LoadTicketAsync(comment.TicketId, ct);
            if (ticket == null) return;

            List<NotificationRecipient> recipients;
            if (comment.IsInternal)
            {
                // 내부 메모는 이 티켓 담당자에게만(InternalNoteAccess와 같은 규칙).
                // 멘션된 사람도 지금 담당자일 때만 — 그 사이 담당자에서 빠졌으면 볼 수 없는 메모다.
                recipients = Recipients(ticket, creator: null)
                    .Where(r => InternalNoteAccess.CanView(ticket.Assignees, r.UserId)).ToList();
            }
            else
            {
                recipients = Recipients(ticket, creator: null);
                // 이 티켓과 관계없던 사람도 멘션되면 받는다.
                recipients.AddRange(comment.Mentions.Select(m => m.MentionedUser)
                    .Where(u => !string.IsNullOrWhiteSpace(u.Email) && recipients.All(r => r.UserId != u.Id))
                    .Select(u => new NotificationRecipient(u.Id, u.Name, u.Email, [], u.TimeZone, u.Locale))
                    .ToList());
            }

            var mentionedIds = comment.Mentions.Select(m => m.MentionedUserId).ToHashSet();
            var content = new TicketUpdatedContent(ticket, comment.Author, _options.BaseUrl);
            foreach (var recipient in recipients.Where(r => r.UserId != comment.AuthorId))
                _queue.Enqueue(Address(content.BuildComment(recipient, comment, mentionedIds.Contains(recipient.UserId))));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "댓글 {CommentId} 알림 메일을 만들지 못했습니다.", commentId);
        }
    }

    private bool CanSend()
    {
        if (!_options.Email.Enabled) return false;
        if (!string.IsNullOrWhiteSpace(_smtp.Host) && !string.IsNullOrWhiteSpace(_smtp.FromAddress)) return true;

        _logger.LogWarning("알림 메일이 켜져 있지만 Smtp:Host 또는 Smtp:FromAddress가 비어 있어 보내지 않습니다.");
        return false;
    }

    private Task<Ticket?> LoadTicketAsync(int ticketId, CancellationToken ct) =>
        _db.Tickets.AsNoTracking()
            .Include(t => t.Requester)
            .Include(t => t.System)
            .Include(t => t.Category)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .Include(t => t.Observers).ThenInclude(o => o.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

    /// <summary>받는 사람과 그 사람의 역할들(한 사람이 요청자이면서 등록자일 수 있음). 이메일이 없는 사람은 뺀다.</summary>
    public static List<NotificationRecipient> Recipients(Ticket ticket, User? creator)
    {
        var byUser = new Dictionary<int, NotificationRecipient>();
        void Add(User? user, NotificationRole role)
        {
            if (user == null || string.IsNullOrWhiteSpace(user.Email)) return;
            if (!byUser.TryGetValue(user.Id, out var r))
                byUser[user.Id] = r = new NotificationRecipient(user.Id, user.Name, user.Email, [], user.TimeZone, user.Locale);
            if (!r.Roles.Contains(role)) r.Roles.Add(role);
        }

        Add(ticket.Requester, NotificationRole.Requester);
        foreach (var a in ticket.Assignees.OrderByDescending(a => a.IsPrimary).ThenBy(a => a.AssignedAt))
            Add(a.User, a.IsPrimary ? NotificationRole.PrimaryAssignee : NotificationRole.Assignee);
        foreach (var o in ticket.Observers.OrderBy(o => o.AddedAt))
            Add(o.User, NotificationRole.Observer);
        Add(creator, NotificationRole.Creator);
        return byUser.Values.ToList();
    }

    /// <summary>개발·테스트에서 RedirectTo가 있으면 실제 받는 사람 대신 그 주소로(본문에 원래 받는 사람을 적는다).</summary>
    private EmailMessage Address(EmailMessage message)
    {
        var redirect = _options.Email.RedirectTo?.Trim();
        if (string.IsNullOrEmpty(redirect)) return message;

        var note = $"[테스트 발송] 원래 받는 사람: {message.ToName} <{message.ToAddress}>";
        return message with
        {
            ToAddress = redirect,
            Subject = $"[TEST → {message.ToName}] {message.Subject}",
            HtmlBody = $"<p style=\"background:#fff3cd;padding:8px 12px;font-size:12px\">{System.Net.WebUtility.HtmlEncode(note)}</p>{message.HtmlBody}",
            TextBody = $"{note}\n\n{message.TextBody}",
        };
    }
}

/// <summary>받는 사람이 이 티켓에서 맡은 역할. 메일에 쓸 문구는 받는 사람 언어로 TicketCreatedContent가 고른다.</summary>
public enum NotificationRole { Requester, PrimaryAssignee, Assignee, Observer, Creator }

/// <param name="TimeZone">받는 사람의 시간대(IANA). null이면 Notifications:TimeZone 기본값.</param>
/// <param name="Locale">받는 사람의 언어(User.Locale, "ko"|"en"). null이면 기본(한국어) — 한 번도 접속하지 않은 사람 등.</param>
public sealed record NotificationRecipient(int UserId, string Name, string Email, List<NotificationRole> Roles,
    string? TimeZone = null, string? Locale = null);
