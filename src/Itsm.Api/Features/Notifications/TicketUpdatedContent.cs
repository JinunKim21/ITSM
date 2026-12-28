using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Notifications;

/// <summary>
/// 생성 이후의 메일 내용: 담당자 지정·해결·재오픈(저장 1번을 한 통으로), 댓글·멘션·내부 메모.
/// 언어는 받는 사람 기준, 모양은 TicketMailLayout. 사람이 쓴 댓글·사유는 번역하지 않는다.
/// </summary>
public sealed class TicketUpdatedContent
{
    private readonly Ticket _ticket;
    private readonly string? _actorName;
    private readonly string _baseUrl;

    /// <param name="ticket">Requester, System, Category, Assignees.User가 Include된, 저장 후의 티켓.</param>
    /// <param name="actor">바꾼 사람·댓글 작성자.</param>
    public TicketUpdatedContent(Ticket ticket, User? actor, string baseUrl)
    {
        _ticket = ticket;
        _actorName = actor?.Name;
        _baseUrl = baseUrl;
    }

    // ---- 메일 문구 (한국어·영어) ----
    private static class Text
    {
        // 제목에 들어가는 종류
        public static readonly LocalizedText AssignedKind = new("담당자 지정", "Assigned to you");
        public static readonly LocalizedText CommentKind = new("새 댓글", "New comment");
        public static readonly LocalizedText InternalNoteKind = new("새 내부 메모", "New internal note");
        public static readonly LocalizedText MentionKind = new("멘션", "You were mentioned");

        // 본문
        public static readonly LocalizedText SomeoneFallback = new("다른 사용자", "Someone");
        public static readonly LocalizedText Assignee = new("담당자", "assignee");
        public static readonly LocalizedText PrimaryAssignee = new("대표 담당자", "primary assignee");
        public static readonly LocalizedText StatusLabel = new("상태", "Status");
        public static readonly LocalizedText Reason = new("사유", "Reason");
        public static readonly LocalizedText Comment = new("댓글", "Comment");
        public static readonly LocalizedText InternalNote = new("내부 메모 (담당자만 볼 수 있음)", "Internal note (visible to assignees only)");

        public static MailIntro Assigned(string? l, string actor, string to, bool primary) => new(
            new LocalizedText($"{actor}님이 {to}님을 이 티켓의 ", $"{to}, {actor} made you the ").For(l),
            (primary ? PrimaryAssignee : Assignee).For(l),
            new LocalizedText("로 지정했습니다.", " of this ticket.").For(l));

        public static MailIntro StatusChanged(string? l, string actor, TicketStatus status) => new(
            new LocalizedText($"{actor}님이 티켓 상태를 ", $"{actor} changed the ticket status to ").For(l),
            EnumLabels.Status[status].For(l),
            new LocalizedText("(으)로 바꿨습니다.", ".").For(l));

        public static MailIntro Commented(string? l, string actor, bool isInternal) => new(
            new LocalizedText($"{actor}님이 ", $"{actor} added ").For(l),
            (isInternal ? new LocalizedText("내부 메모", "an internal note") : new LocalizedText("댓글", "a comment")).For(l),
            new LocalizedText(isInternal ? "를 남겼습니다." : "을 남겼습니다.", " to this ticket.").For(l));

        public static MailIntro Mentioned(string? l, string actor, string to, bool isInternal) => new(
            isInternal
                ? new LocalizedText($"{actor}님이 내부 메모에서 {to}님을 ", $"{to}, {actor} ").For(l)
                : new LocalizedText($"{actor}님이 댓글에서 {to}님을 ", $"{to}, {actor} ").For(l),
            new LocalizedText("멘션", "mentioned you").For(l),
            (isInternal
                ? new LocalizedText("했습니다.", " in an internal note.")
                : new LocalizedText("했습니다.", " in a comment.")).For(l));
    }

    /// <summary>저장 1번에 대한 메일. 새 담당자이면서 상태도 바뀌었으면 한 통에 두 줄로 쓴다(제목은 담당자 지정).</summary>
    /// <param name="newlyAssigned">받는 사람이 이번 저장으로 담당자가 됐는지.</param>
    /// <param name="status">알릴 상태 변경(해결됨·재오픈). 없으면 null.</param>
    public EmailMessage BuildChange(NotificationRecipient to, bool newlyAssigned, TicketStatus? status, string? reason)
    {
        var lang = to.Locale;
        var actor = _actorName ?? Text.SomeoneFallback.For(lang);
        var intro = new List<MailIntro>();
        var sections = new List<(string, string)>();

        if (newlyAssigned)
            intro.Add(Text.Assigned(lang, actor, to.Name, to.Roles.Contains(NotificationRole.PrimaryAssignee)));
        if (status is { } s)
        {
            intro.Add(Text.StatusChanged(lang, actor, s));
            if (!string.IsNullOrWhiteSpace(reason)) sections.Add((Text.Reason.For(lang), reason));
        }
        // 새 담당자는 티켓을 처음 보는 것이므로 요청 내용도 싣는다.
        if (newlyAssigned) sections.Add((TicketMailLayout.RequestDetails.For(lang), _ticket.Description));

        var kind = newlyAssigned ? Text.AssignedKind : EnumLabels.Status[status!.Value];
        return Build(to, kind, intro, sections);
    }

    public EmailMessage BuildComment(NotificationRecipient to, TicketComment comment, bool mentioned)
    {
        var lang = to.Locale;
        var actor = _actorName ?? Text.SomeoneFallback.For(lang);
        var kind = mentioned ? Text.MentionKind : comment.IsInternal ? Text.InternalNoteKind : Text.CommentKind;
        var intro = mentioned
            ? Text.Mentioned(lang, actor, to.Name, comment.IsInternal)
            : Text.Commented(lang, actor, comment.IsInternal);
        return Build(to, kind, [intro],
            [((comment.IsInternal ? Text.InternalNote : Text.Comment).For(lang), comment.Body)]);
    }

    private EmailMessage Build(NotificationRecipient to, LocalizedText kind, IReadOnlyList<MailIntro> intro,
        IReadOnlyList<(string, string)> sections)
    {
        var rows = TicketMailLayout.CommonRows(_ticket, to.Locale);
        rows.Add((Text.StatusLabel.For(to.Locale), EnumLabels.Status[_ticket.Status].For(to.Locale)));
        return TicketMailLayout.Build(to, _ticket, _baseUrl, TicketMailLayout.Subject(to.Locale, kind, _ticket), intro, rows, sections);
    }
}
