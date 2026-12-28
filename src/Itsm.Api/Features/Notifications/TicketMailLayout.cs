using System.Net;
using System.Text;
using Itsm.Api.Domain;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// 티켓 알림 메일의 공통 모양: 안내 줄 → 제목 → 표 → 본문 구역 → "티켓 열기" 버튼 → 꼬리말.
/// 메일 클라이언트(Outlook)는 CSS 지원이 약해서 표와 인라인 스타일만 쓴다. 글자는 전부 여기서 HTML 인코딩한다.
/// </summary>
public static class TicketMailLayout
{
    /// <summary>요청 내용·댓글은 이 길이까지만 싣고 나머지는 "티켓 열기"로 보게 한다.</summary>
    private const int MaxSectionLength = 1500;

    // ---- 여러 메일이 함께 쓰는 문구 (한국어·영어) ----
    public static readonly LocalizedText RequestDetails = new("요청 내용", "Request details");
    public static readonly LocalizedText TicketNumber = new("티켓 번호", "Ticket");
    public static readonly LocalizedText Requester = new("요청자", "Requester");
    public static readonly LocalizedText SystemLabel = new("시스템", "System");
    public static readonly LocalizedText CategoryLabel = new("카테고리", "Category");
    public static readonly LocalizedText Assignees = new("담당자", "Assignees");
    private static readonly LocalizedText Unassigned = new("미지정", "Unassigned");
    private static readonly LocalizedText PrimarySuffix = new("(대표)", " (primary)");
    private static readonly LocalizedText OpenTicket = new("티켓 열기", "Open ticket");
    private static readonly LocalizedText Footer = new(
        "이 메일은 ITSM 헬프데스크에서 자동으로 보냈습니다. 회신하지 마세요.",
        "This email was sent automatically by the ITSM help desk. Please do not reply.");

    public static string Subject(string? locale, LocalizedText kind, Ticket ticket) =>
        $"[ITSM] {kind.For(locale)} · {ticket.TicketNumber} · {ticket.Title}";

    /// <param name="intro">맨 위 안내 줄들(한 저장에 여러 일이 있었으면 여러 줄).</param>
    /// <param name="sections">본문 구역(요청 내용·댓글·사유). 길면 잘린다.</param>
    public static EmailMessage Build(NotificationRecipient to, Ticket ticket, string baseUrl, string subject,
        IReadOnlyList<MailIntro> intro, IReadOnlyList<(string Label, string Value)> rows,
        IReadOnlyList<(string Label, string Body)> sections)
    {
        var lang = to.Locale;
        var link = string.IsNullOrWhiteSpace(baseUrl) ? null : $"{baseUrl.TrimEnd('/')}/tickets/{ticket.Id}";

        // ---- HTML ----
        var h = new StringBuilder();
        h.Append("<div style=\"font-family:'Malgun Gothic','Segoe UI',sans-serif;font-size:14px;color:#1f2937;max-width:640px\">");
        foreach (var line in intro)
            h.Append($"<p style=\"margin:0 0 4px;font-size:12px;color:#6b7280\">{E(line.Before)}<b>{E(line.Emphasis)}</b>{E(line.After)}</p>");
        h.Append($"<h2 style=\"margin:0 0 12px;font-size:18px\">{E(ticket.Title)}</h2>");
        h.Append("<table cellpadding=\"6\" cellspacing=\"0\" style=\"border-collapse:collapse;font-size:13px;width:100%\">");
        foreach (var (label, value) in rows)
            h.Append($"<tr><td style=\"width:90px;color:#6b7280;border-bottom:1px solid #e5e7eb;vertical-align:top\">{E(label)}</td><td style=\"border-bottom:1px solid #e5e7eb\">{E(value)}</td></tr>");
        h.Append("</table>");
        foreach (var (label, body) in sections)
        {
            h.Append($"<p style=\"margin:16px 0 4px;font-size:12px;color:#6b7280\">{E(label)}</p>");
            h.Append($"<div style=\"white-space:pre-wrap;background:#f3f4f6;border-radius:6px;padding:10px 12px;font-size:13px\">{E(Shorten(body))}</div>");
        }
        if (link != null)
            h.Append($"<p style=\"margin:20px 0\"><a href=\"{E(link)}\" style=\"background:#2563eb;color:#ffffff;text-decoration:none;padding:9px 16px;border-radius:6px;font-size:13px\">{E(OpenTicket.For(lang))}</a></p>");
        h.Append($"<p style=\"margin-top:24px;font-size:11px;color:#9ca3af\">{E(Footer.For(lang))}</p>");
        h.Append("</div>");

        // ---- 텍스트 (HTML을 못 보는 클라이언트용) ----
        var t = new StringBuilder();
        foreach (var line in intro) t.AppendLine($"{line.Before}{line.Emphasis}{line.After}");
        t.AppendLine();
        t.AppendLine(ticket.Title);
        foreach (var (label, value) in rows) t.AppendLine($"{label}: {value}");
        foreach (var (label, body) in sections)
        {
            t.AppendLine();
            t.AppendLine($"{label}:");
            t.AppendLine(Shorten(body));
        }
        if (link != null) { t.AppendLine(); t.AppendLine($"{OpenTicket.For(lang)}: {link}"); }

        return new EmailMessage(to.Email, to.Name, subject, h.ToString(), t.ToString());
    }

    /// <summary>모든 메일 표의 앞부분: 번호·요청자(부서)·시스템·카테고리·담당자. 시스템·카테고리 이름은 번역하지 않는다.</summary>
    public static List<(string Label, string Value)> CommonRows(Ticket ticket, string? lang)
    {
        var requester = ticket.Requester;
        var assignees = ticket.Assignees
            .OrderByDescending(a => a.IsPrimary).ThenBy(a => a.AssignedAt)
            .Select(a => a.IsPrimary && ticket.Assignees.Count > 1 ? $"{a.User.Name}{PrimarySuffix.For(lang)}" : a.User.Name)
            .ToList();
        return
        [
            (TicketNumber.For(lang), ticket.TicketNumber),
            (Requester.For(lang), string.IsNullOrWhiteSpace(requester.Department) ? requester.Name : $"{requester.Name} ({requester.Department})"),
            (SystemLabel.For(lang), ticket.System.Name),
            (CategoryLabel.For(lang), ticket.Category.Name),
            (Assignees.For(lang), assignees.Count > 0 ? string.Join(", ", assignees) : Unassigned.For(lang)),
        ];
    }

    private static string Shorten(string s) => s.Length > MaxSectionLength ? s[..MaxSectionLength] + "…" : s;

    private static string E(string s) => WebUtility.HtmlEncode(s);
}

/// <summary>안내 줄 하나. 가운데 Emphasis만 굵게 쓴다.</summary>
public sealed record MailIntro(string Before, string Emphasis, string After);
