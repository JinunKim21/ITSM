namespace Itsm.Api.Domain;

public class Ticket
{
    public int Id { get; set; }

    /// <summary>"HD-1042" 형식의 사람이 읽는 티켓 번호.</summary>
    public string TicketNumber { get; set; } = null!;

    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;

    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;

    /// <summary>요청 대상 시스템(관리자가 목록 관리). 2026-12-21 유형(Type)을 대체.</summary>
    public int SystemId { get; set; }
    public TicketSystem System { get; set; } = null!;

    /// <summary>요청 성격 카테고리(관리자가 목록 관리). SLA 정책은 카테고리별.</summary>
    public int CategoryId { get; set; }
    public TicketCategory Category { get; set; } = null!;

    public TicketStatus Status { get; set; }

    /// <summary>
    /// 처리중 상태에서 SLA 타이머를 정지시키는 지연 사유. null이면 정지 중이 아님.
    /// 값이 바뀔 때마다 TicketStatusEvent에 IsSlaPauseEvent=true로 기록된다 (Phase 3).
    /// </summary>
    public PingPongReason? PingPongReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    /// <summary>
    /// 낙관적 동시성 토큰(SQL Server rowversion). 티켓 행이 UPDATE될 때마다 DB가 자동으로 올린다.
    /// EF가 UPDATE의 WHERE 절에 이 값을 넣으므로, 읽은 뒤 저장하기 전에 다른 요청이 같은 티켓을 바꿨으면
    /// DbUpdateConcurrencyException이 난다(→ Shared/ConcurrencyConflictFilter가 409로 바꿈).
    /// 코드에서 직접 값을 쓰지 말 것.
    /// </summary>
    public byte[] RowVersion { get; set; } = null!;

    /// <summary>이 티켓이 다른 티켓의 중복으로 판정된 경우 원본 티켓 참조. 지금은 지정하는 기능이 없다(CLAUDE.md "중복 티켓 지정").</summary>
    public int? DuplicateOfTicketId { get; set; }
    public Ticket? DuplicateOfTicket { get; set; }

    public ICollection<TicketAssignee> Assignees { get; set; } = new List<TicketAssignee>();
    public ICollection<TicketObserver> Observers { get; set; } = new List<TicketObserver>();
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketStatusEvent> StatusEvents { get; set; } = new List<TicketStatusEvent>();
    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public ICollection<TicketFieldChange> FieldChanges { get; set; } = new List<TicketFieldChange>();
}
