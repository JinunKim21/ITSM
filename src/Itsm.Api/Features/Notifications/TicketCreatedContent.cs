using System.Globalization;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// "새 티켓 접수" 메일 내용. 받는 사람마다 맨 위 "회원님은 이 티켓의 ○○입니다" 줄과 언어·시각이 다르다.
/// 언어는 받는 사람의 User.Locale(요청을 보낸 사람의 언어가 아님 — 한국 직원이 만든 티켓도 미국 직원에게는 영어로).
/// 사람이 입력한 내용(제목·요청 내용)과 이름·부서는 번역하지 않는다. 모양은 TicketMailLayout.
/// </summary>
public sealed class TicketCreatedContent
{
    private readonly Ticket _ticket;
    private readonly User? _creator;
    private readonly string _baseUrl;
    private readonly string _defaultTimeZone;

    /// <param name="ticket">Requester, System, Category, Assignees.User, Observers.User가 Include된 티켓.</param>
    /// <param name="defaultTimeZone">받는 사람 시간대를 모를 때 쓰는 시간대(IANA, Notifications:TimeZone).</param>
    public TicketCreatedContent(Ticket ticket, User? creator, string baseUrl, string defaultTimeZone)
    {
        _ticket = ticket;
        _creator = creator;
        _baseUrl = baseUrl;
        _defaultTimeZone = defaultTimeZone;
    }

    // ---- 메일 문구 (한국어·영어) ----
    private static class Text
    {
        public static readonly LocalizedText NewTicket = new("새 티켓 접수", "New ticket");
        public static readonly LocalizedText Observers = new("참조자", "Watchers");
        public static readonly LocalizedText Creator = new("등록자", "Created by");
        public static readonly LocalizedText ReceivedAt = new("접수 시각", "Received");
        public static readonly LocalizedText YouAreAfter = new("입니다.", " of this ticket.");

        public static readonly IReadOnlyDictionary<NotificationRole, LocalizedText> Roles = new Dictionary<NotificationRole, LocalizedText>
        {
            [NotificationRole.Requester] = new("요청자", "requester"),
            [NotificationRole.PrimaryAssignee] = new("대표 담당자", "primary assignee"),
            [NotificationRole.Assignee] = new("담당자", "assignee"),
            [NotificationRole.Observer] = new("참조자", "watcher"),
            [NotificationRole.Creator] = new("등록자", "creator"),
        };

        public static MailIntro YouAre(string? locale, string name, string roles) => new(
            new LocalizedText($"{name}님은 이 티켓의 ", $"{name}, you are receiving this as the ").For(locale),
            roles, YouAreAfter.For(locale));

        public static string JoinRoles(string? locale, IEnumerable<NotificationRole> roles) =>
            string.Join(new LocalizedText("·", " / ").For(locale), roles.Select(r => Roles[r].For(locale)));
    }

    public EmailMessage Build(NotificationRecipient to)
    {
        var lang = to.Locale;
        return TicketMailLayout.Build(to, _ticket, _baseUrl,
            TicketMailLayout.Subject(lang, Text.NewTicket, _ticket),
            [Text.YouAre(lang, to.Name, Text.JoinRoles(lang, to.Roles))],
            Rows(to),
            [(TicketMailLayout.RequestDetails.For(lang), _ticket.Description)]);
    }

    private List<(string Label, string Value)> Rows(NotificationRecipient to)
    {
        var lang = to.Locale;
        var observers = _ticket.Observers.OrderBy(o => o.AddedAt).Select(o => o.User.Name).ToList();
        // 접수 시각은 받는 사람의 시간대로(해외 법인 직원 등). 어느 시간대인지 헷갈리지 않게 GMT 오프셋을 붙인다.
        var tz = TimeZones.Resolve(to.TimeZone, _defaultTimeZone);
        var createdUtc = DateTime.SpecifyKind(_ticket.CreatedAt, DateTimeKind.Utc);
        var created = TimeZoneInfo.ConvertTimeFromUtc(createdUtc, tz);

        var rows = TicketMailLayout.CommonRows(_ticket, lang);
        if (observers.Count > 0) rows.Add((Text.Observers.For(lang), string.Join(", ", observers)));
        if (_creator != null && _creator.Id != _ticket.RequesterId) rows.Add((Text.Creator.For(lang), _creator.Name));
        // 날짜 형식은 두 언어 모두 2026-12-15 09:30 (헷갈리지 않는 ISO 형태, 24시간제)
        rows.Add((Text.ReceivedAt.For(lang), $"{created.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} ({TimeZones.OffsetLabel(tz, createdUtc)})"));
        return rows;
    }
}
