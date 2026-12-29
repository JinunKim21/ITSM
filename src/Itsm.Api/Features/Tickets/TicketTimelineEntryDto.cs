using Itsm.Api.Domain;

namespace Itsm.Api.Features.Tickets;

/// <summary>
/// 티켓 상세 화면의 시간순 타임라인 항목. TicketComment·TicketStatusEvent·TicketFieldChange는 DB에서는
/// 별도 테이블이지만(설계 원칙 — 각자 자기 도메인 책임만 짐), 이 DTO에서만 병합해서 내려준다.
/// Kind에 따라 해당하는 필드만 채워진다(ChangedBy*는 StatusChange·FieldChange 공용).
/// </summary>
public class TicketTimelineEntryDto
{
    public string Kind { get; set; } = null!; // "Comment" | "StatusChange" | "FieldChange"
    public DateTime CreatedAt { get; set; }

    // ---- Kind == "Comment" ----
    public int? CommentId { get; set; }
    public int? AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public string? Body { get; set; }
    public bool? IsInternal { get; set; }
    public List<int>? MentionedUserIds { get; set; }

    // ---- Kind == "StatusChange" ----
    public int? StatusEventId { get; set; }
    public TicketStatus? FromStatus { get; set; }
    public TicketStatus? ToStatus { get; set; }
    public PingPongReason? PingPongReason { get; set; }
    public bool? IsSlaPauseEvent { get; set; }
    public int? ChangedById { get; set; }
    public string? ChangedByName { get; set; }
    public string? Reason { get; set; }

    /// <summary>시스템이 남긴 이벤트면 사유 코드 — 화면은 Reason 대신 이 코드를 번역해 보여 준다.</summary>
    public SystemReason? SystemReason { get; set; }
    public int? SystemReasonValue { get; set; }

    // ---- Kind == "FieldChange" ----
    public int? FieldChangeId { get; set; }
    public TicketChangeField? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}
