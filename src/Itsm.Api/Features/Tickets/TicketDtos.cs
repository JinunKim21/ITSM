using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Observers;

namespace Itsm.Api.Features.Tickets;

/// <summary>티켓 상세 모달용. 댓글+상태이력을 시간순 병합한 Timeline을 포함.</summary>
public class TicketDetailDto
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;

    public int RequesterId { get; set; }
    public string RequesterName { get; set; } = null!;

    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public int? DuplicateOfTicketId { get; set; }

    public List<AssigneeDto> Assignees { get; set; } = new();

    /// <summary>담당자가 아닌 참조자. 목록 DTO에는 노출하지 않는다.</summary>
    public List<ObserverDto> Observers { get; set; } = new();

    public bool IsSlaPaused { get; set; }
    public bool IsOverdue { get; set; }

    /// <summary>SlaCalculator.CalculatePausedDurationAsync 결과 (분 단위, 소수 가능).</summary>
    public double PausedDurationMinutes { get; set; }

    public List<TicketTimelineEntryDto> Timeline { get; set; } = new();
}

/// <summary>
/// POST /api/tickets 요청 본문.
/// CreatedByUserId: 이 티켓 접수를 실제로 등록한 상담원(요청자 본인이 아닐 수 있음 — 전화 접수 등).
/// 지정하지 않으면 RequesterId로 대체한다. TODO(인증 연동 전 임시 필드).
/// </summary>
public class CreateTicketRequest
{
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public int RequesterId { get; set; }
    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }
    public int? CreatedByUserId { get; set; }

    /// <summary>생성과 동시에 지정할 참조자. 생략 가능. 티켓과 같은 SaveChanges로 저장된다.</summary>
    public List<AddObserverRequest>? Observers { get; set; }
}

/// <summary>PATCH /api/tickets/{id} — 상태를 제외한 일반 필드 수정. 모든 필드는 선택적(null이면 미변경).</summary>
public class UpdateTicketRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public TicketType? Type { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? DuplicateOfTicketId { get; set; }
}
