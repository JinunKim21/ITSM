using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// 티켓 알림. 지금은 "티켓 생성" 메일만 있다 — 받는 사람: 등록자·요청자·담당자·참조자 전원(같은 사람은 한 통).
/// Teams 개인 알림은 Entra ID 연동 이후 같은 지점(받는 사람 계산)을 재사용해 붙인다(CLAUDE.md "Teams 방향 결정").
/// 알림 실패가 업무(티켓 저장)를 막지 않도록 여기서는 예외를 밖으로 던지지 않는다.
/// </summary>
public interface ITicketNotificationService
{
    /// <param name="createdById">등록자 = 티켓을 만든 로그인 사용자.</param>
    Task TicketCreatedAsync(int ticketId, int createdById, CancellationToken ct = default);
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
        if (!_options.Email.Enabled) return;
        if (string.IsNullOrWhiteSpace(_smtp.Host) || string.IsNullOrWhiteSpace(_smtp.FromAddress))
        {
            _logger.LogWarning("알림 메일이 켜져 있지만 Smtp:Host 또는 Smtp:FromAddress가 비어 있어 보내지 않습니다.");
            return;
        }

        try
        {
            var ticket = await _db.Tickets.AsNoTracking()
                .Include(t => t.Requester)
                .Include(t => t.System)
                .Include(t => t.Category)
                .Include(t => t.Assignees).ThenInclude(a => a.User)
                .Include(t => t.Observers).ThenInclude(o => o.User)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == ticketId, ct);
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
