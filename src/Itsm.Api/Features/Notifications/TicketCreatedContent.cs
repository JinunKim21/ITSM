using System.Net;
using System.Text;
using Itsm.Api.Domain;
using Itsm.Api.Shared;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// "새 티켓 접수" 메일 내용. 받는 사람마다 맨 위 "회원님은 이 티켓의 ○○입니다" 줄만 다르다.
/// 메일 클라이언트(Outlook)는 CSS 지원이 약해서 표와 인라인 스타일만 쓴다. 사용자 입력은 전부 HTML 인코딩.
/// </summary>
public sealed class TicketCreatedContent
{
    /// <summary>요청 내용은 이 길이까지만 싣고 나머지는 "티켓 열기"로 보게 한다.</summary>
    private const int MaxDescriptionLength = 1500;

    private readonly Ticket _ticket;
    private readonly User? _creator;
    private readonly string? _link;
    private readonly string _defaultTimeZone;

    /// <param name="ticket">Requester, Assignees.User, Observers.User가 Include된 티켓.</param>
    /// <param name="defaultTimeZone">받는 사람 시간대를 모를 때 쓰는 시간대(IANA, Notifications:TimeZone).</param>
    public TicketCreatedContent(Ticket ticket, User? creator, string baseUrl, string defaultTimeZone)
    {
        _ticket = ticket;
        _creator = creator;
        _link = string.IsNullOrWhiteSpace(baseUrl) ? null : $"{baseUrl.TrimEnd('/')}/tickets/{ticket.Id}";
        _defaultTimeZone = defaultTimeZone;
    }

    public string Subject =>
        $"[ITSM] {(_ticket.Priority == TicketPriority.Urgent ? "[긴급] " : "")}새 티켓 접수 · {_ticket.TicketNumber} · {_ticket.Title}";

    public EmailMessage Build(NotificationRecipient to)
    {
        var roles = string.Join("·", to.Roles);
        var rows = Rows(to);
        var description = _ticket.Description.Length > MaxDescriptionLength
            ? _ticket.Description[..MaxDescriptionLength] + "…"
            : _ticket.Description;

        // ---- HTML ----
        var h = new StringBuilder();
        h.Append("<div style=\"font-family:'Malgun Gothic',sans-serif;font-size:14px;color:#1f2937;max-width:640px\">");
        h.Append($"<p style=\"margin:0 0 4px;font-size:12px;color:#6b7280\">{E(to.Name)}님은 이 티켓의 <b>{E(roles)}</b>입니다.</p>");
        h.Append($"<h2 style=\"margin:0 0 12px;font-size:18px\">{(_ticket.Priority == TicketPriority.Urgent ? "<span style=\"color:#dc2626\">[긴급]</span> " : "")}{E(_ticket.Title)}</h2>");
        h.Append("<table cellpadding=\"6\" cellspacing=\"0\" style=\"border-collapse:collapse;font-size:13px;width:100%\">");
        foreach (var (label, value) in rows)
            h.Append($"<tr><td style=\"width:90px;color:#6b7280;border-bottom:1px solid #e5e7eb;vertical-align:top\">{E(label)}</td><td style=\"border-bottom:1px solid #e5e7eb\">{E(value)}</td></tr>");
        h.Append("</table>");
        h.Append("<p style=\"margin:16px 0 4px;font-size:12px;color:#6b7280\">요청 내용</p>");
        h.Append($"<div style=\"white-space:pre-wrap;background:#f3f4f6;border-radius:6px;padding:10px 12px;font-size:13px\">{E(description)}</div>");
        if (_link != null)
            h.Append($"<p style=\"margin:20px 0\"><a href=\"{E(_link)}\" style=\"background:#2563eb;color:#ffffff;text-decoration:none;padding:9px 16px;border-radius:6px;font-size:13px\">티켓 열기</a></p>");
        h.Append("<p style=\"margin-top:24px;font-size:11px;color:#9ca3af\">이 메일은 ITSM 헬프데스크에서 자동으로 보냈습니다. 회신하지 마세요.</p>");
        h.Append("</div>");

        // ---- 텍스트 (HTML을 못 보는 클라이언트용) ----
        var t = new StringBuilder();
        t.AppendLine($"{to.Name}님은 이 티켓의 {roles}입니다.");
        t.AppendLine();
        t.AppendLine(_ticket.Title);
        foreach (var (label, value) in rows) t.AppendLine($"{label}: {value}");
        t.AppendLine();
        t.AppendLine("요청 내용:");
        t.AppendLine(description);
        if (_link != null) { t.AppendLine(); t.AppendLine($"티켓 열기: {_link}"); }

        return new EmailMessage(to.Email, to.Name, Subject, h.ToString(), t.ToString());
    }

    private List<(string Label, string Value)> Rows(NotificationRecipient to)
    {
        var assignees = _ticket.Assignees
            .OrderByDescending(a => a.IsPrimary).ThenBy(a => a.AssignedAt)
            .Select(a => a.IsPrimary && _ticket.Assignees.Count > 1 ? $"{a.User.Name}(대표)" : a.User.Name)
            .ToList();
        var observers = _ticket.Observers.OrderBy(o => o.AddedAt).Select(o => o.User.Name).ToList();
        // 접수 시각은 받는 사람의 시간대로(해외 법인 직원 등). 어느 시간대인지 헷갈리지 않게 GMT 오프셋을 붙인다.
        var tz = TimeZones.Resolve(to.TimeZone, _defaultTimeZone);
        var createdUtc = DateTime.SpecifyKind(_ticket.CreatedAt, DateTimeKind.Utc);
        var created = TimeZoneInfo.ConvertTimeFromUtc(createdUtc, tz);

        var rows = new List<(string, string)>
        {
            ("티켓 번호", _ticket.TicketNumber),
            ("요청자", string.IsNullOrWhiteSpace(_ticket.Requester.Department) ? _ticket.Requester.Name : $"{_ticket.Requester.Name} ({_ticket.Requester.Department})"),
            ("유형", EnumLabels.Type[_ticket.Type]),
            ("우선순위", EnumLabels.Priority[_ticket.Priority]),
            ("담당자", assignees.Count > 0 ? string.Join(", ", assignees) : "미지정"),
        };
        if (observers.Count > 0) rows.Add(("참조자", string.Join(", ", observers)));
        if (_creator != null && _creator.Id != _ticket.RequesterId) rows.Add(("등록자", _creator.Name));
        rows.Add(("접수 시각", $"{created:yyyy-MM-dd HH:mm} ({TimeZones.OffsetLabel(tz, createdUtc)})"));
        return rows;
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);
}
