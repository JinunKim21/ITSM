using System.Globalization;
using System.Net;
using System.Text;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// "새 티켓 접수" 메일 내용. 받는 사람마다 맨 위 "회원님은 이 티켓의 ○○입니다" 줄과 언어·시각이 다르다.
/// 언어는 받는 사람의 User.Locale(요청을 보낸 사람의 언어가 아님 — 한국 직원이 만든 티켓도 미국 직원에게는 영어로).
/// 메일 클라이언트(Outlook)는 CSS 지원이 약해서 표와 인라인 스타일만 쓴다. 사용자 입력은 전부 HTML 인코딩.
/// 사람이 입력한 내용(제목·요청 내용)과 이름·부서는 번역하지 않는다.
/// </summary>
public sealed class TicketCreatedContent
{
    /// <summary>요청 내용은 이 길이까지만 싣고 나머지는 "티켓 열기"로 보게 한다.</summary>
    private const int MaxDescriptionLength = 1500;

    private readonly Ticket _ticket;
    private readonly User? _creator;
    private readonly string? _link;
    private readonly string _defaultTimeZone;

    /// <param name="ticket">Requester, System, Category, Assignees.User, Observers.User가 Include된 티켓.</param>
    /// <param name="defaultTimeZone">받는 사람 시간대를 모를 때 쓰는 시간대(IANA, Notifications:TimeZone).</param>
    public TicketCreatedContent(Ticket ticket, User? creator, string baseUrl, string defaultTimeZone)
    {
        _ticket = ticket;
        _creator = creator;
        _link = string.IsNullOrWhiteSpace(baseUrl) ? null : $"{baseUrl.TrimEnd('/')}/tickets/{ticket.Id}";
        _defaultTimeZone = defaultTimeZone;
    }

    // ---- 메일 문구 (한국어·영어) ----
    private static class Text
    {
        public static readonly LocalizedText Urgent = new("긴급", "Urgent");
        public static readonly LocalizedText NewTicket = new("새 티켓 접수", "New ticket");
        public static readonly LocalizedText RequestDetails = new("요청 내용", "Request details");
        public static readonly LocalizedText OpenTicket = new("티켓 열기", "Open ticket");
        public static readonly LocalizedText Footer = new(
            "이 메일은 ITSM 헬프데스크에서 자동으로 보냈습니다. 회신하지 마세요.",
            "This email was sent automatically by the ITSM help desk. Please do not reply.");
        public static readonly LocalizedText TicketNumber = new("티켓 번호", "Ticket");
        public static readonly LocalizedText Requester = new("요청자", "Requester");
        public static readonly LocalizedText SystemLabel = new("시스템", "System");
        public static readonly LocalizedText CategoryLabel = new("카테고리", "Category");
        public static readonly LocalizedText Priority = new("우선순위", "Priority");
        public static readonly LocalizedText Assignees = new("담당자", "Assignees");
        public static readonly LocalizedText Unassigned = new("미지정", "Unassigned");
        public static readonly LocalizedText PrimarySuffix = new("(대표)", " (primary)");
        public static readonly LocalizedText Observers = new("참조자", "Watchers");
        public static readonly LocalizedText Creator = new("등록자", "Created by");
        public static readonly LocalizedText ReceivedAt = new("접수 시각", "Received");

        public static readonly IReadOnlyDictionary<NotificationRole, LocalizedText> Roles = new Dictionary<NotificationRole, LocalizedText>
        {
            [NotificationRole.Requester] = new("요청자", "requester"),
            [NotificationRole.PrimaryAssignee] = new("대표 담당자", "primary assignee"),
            [NotificationRole.Assignee] = new("담당자", "assignee"),
            [NotificationRole.Observer] = new("참조자", "watcher"),
            [NotificationRole.Creator] = new("등록자", "creator"),
        };

        /// <summary>맨 위 안내 줄. roles는 이미 HTML 인코딩/강조된 문자열일 수 있다.</summary>
        public static string YouAre(string? locale, string name, string roles) => new LocalizedText(
            $"{name}님은 이 티켓의 {roles}입니다.",
            $"{name}, you are receiving this as the {roles} of this ticket.").For(locale);

        public static string JoinRoles(string? locale, IEnumerable<NotificationRole> roles) =>
            string.Join(new LocalizedText("·", " / ").For(locale), roles.Select(r => Roles[r].For(locale)));
    }

    public string Subject(string? locale) =>
        $"[ITSM] {(_ticket.Priority == TicketPriority.Urgent ? $"[{Text.Urgent.For(locale)}] " : "")}{Text.NewTicket.For(locale)} · {_ticket.TicketNumber} · {_ticket.Title}";

    public EmailMessage Build(NotificationRecipient to)
    {
        var lang = to.Locale;
        var roles = Text.JoinRoles(lang, to.Roles);
        var rows = Rows(to);
        var description = _ticket.Description.Length > MaxDescriptionLength
            ? _ticket.Description[..MaxDescriptionLength] + "…"
            : _ticket.Description;

        // ---- HTML ----
        var h = new StringBuilder();
        h.Append("<div style=\"font-family:'Malgun Gothic','Segoe UI',sans-serif;font-size:14px;color:#1f2937;max-width:640px\">");
        h.Append($"<p style=\"margin:0 0 4px;font-size:12px;color:#6b7280\">{Text.YouAre(lang, E(to.Name), $"<b>{E(roles)}</b>")}</p>");
        h.Append($"<h2 style=\"margin:0 0 12px;font-size:18px\">{(_ticket.Priority == TicketPriority.Urgent ? $"<span style=\"color:#dc2626\">[{E(Text.Urgent.For(lang))}]</span> " : "")}{E(_ticket.Title)}</h2>");
        h.Append("<table cellpadding=\"6\" cellspacing=\"0\" style=\"border-collapse:collapse;font-size:13px;width:100%\">");
        foreach (var (label, value) in rows)
            h.Append($"<tr><td style=\"width:90px;color:#6b7280;border-bottom:1px solid #e5e7eb;vertical-align:top\">{E(label)}</td><td style=\"border-bottom:1px solid #e5e7eb\">{E(value)}</td></tr>");
        h.Append("</table>");
        h.Append($"<p style=\"margin:16px 0 4px;font-size:12px;color:#6b7280\">{E(Text.RequestDetails.For(lang))}</p>");
        h.Append($"<div style=\"white-space:pre-wrap;background:#f3f4f6;border-radius:6px;padding:10px 12px;font-size:13px\">{E(description)}</div>");
        if (_link != null)
            h.Append($"<p style=\"margin:20px 0\"><a href=\"{E(_link)}\" style=\"background:#2563eb;color:#ffffff;text-decoration:none;padding:9px 16px;border-radius:6px;font-size:13px\">{E(Text.OpenTicket.For(lang))}</a></p>");
        h.Append($"<p style=\"margin-top:24px;font-size:11px;color:#9ca3af\">{E(Text.Footer.For(lang))}</p>");
        h.Append("</div>");

        // ---- 텍스트 (HTML을 못 보는 클라이언트용) ----
        var t = new StringBuilder();
        t.AppendLine(Text.YouAre(lang, to.Name, roles));
        t.AppendLine();
        t.AppendLine(_ticket.Title);
        foreach (var (label, value) in rows) t.AppendLine($"{label}: {value}");
        t.AppendLine();
        t.AppendLine($"{Text.RequestDetails.For(lang)}:");
        t.AppendLine(description);
        if (_link != null) { t.AppendLine(); t.AppendLine($"{Text.OpenTicket.For(lang)}: {_link}"); }

        return new EmailMessage(to.Email, to.Name, Subject(lang), h.ToString(), t.ToString());
    }

    private List<(string Label, string Value)> Rows(NotificationRecipient to)
    {
        var lang = to.Locale;
        var assignees = _ticket.Assignees
            .OrderByDescending(a => a.IsPrimary).ThenBy(a => a.AssignedAt)
            .Select(a => a.IsPrimary && _ticket.Assignees.Count > 1 ? $"{a.User.Name}{Text.PrimarySuffix.For(lang)}" : a.User.Name)
            .ToList();
        var observers = _ticket.Observers.OrderBy(o => o.AddedAt).Select(o => o.User.Name).ToList();
        // 접수 시각은 받는 사람의 시간대로(해외 법인 직원 등). 어느 시간대인지 헷갈리지 않게 GMT 오프셋을 붙인다.
        var tz = TimeZones.Resolve(to.TimeZone, _defaultTimeZone);
        var createdUtc = DateTime.SpecifyKind(_ticket.CreatedAt, DateTimeKind.Utc);
        var created = TimeZoneInfo.ConvertTimeFromUtc(createdUtc, tz);

        var rows = new List<(string, string)>
        {
            (Text.TicketNumber.For(lang), _ticket.TicketNumber),
            (Text.Requester.For(lang), string.IsNullOrWhiteSpace(_ticket.Requester.Department) ? _ticket.Requester.Name : $"{_ticket.Requester.Name} ({_ticket.Requester.Department})"),
            // 시스템·카테고리 이름은 관리자가 입력한 그대로(번역하지 않음).
            (Text.SystemLabel.For(lang), _ticket.System.Name),
            (Text.CategoryLabel.For(lang), _ticket.Category.Name),
            (Text.Priority.For(lang), EnumLabels.Priority[_ticket.Priority].For(lang)),
            (Text.Assignees.For(lang), assignees.Count > 0 ? string.Join(", ", assignees) : Text.Unassigned.For(lang)),
        };
        if (observers.Count > 0) rows.Add((Text.Observers.For(lang), string.Join(", ", observers)));
        if (_creator != null && _creator.Id != _ticket.RequesterId) rows.Add((Text.Creator.For(lang), _creator.Name));
        // 날짜 형식은 두 언어 모두 2026-12-15 09:30 (헷갈리지 않는 ISO 형태, 24시간제)
        rows.Add((Text.ReceivedAt.For(lang), $"{created.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} ({TimeZones.OffsetLabel(tz, createdUtc)})"));
        return rows;
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);
}
