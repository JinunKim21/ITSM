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
/// RequesterId: 요청자(도움이 필요한 직원). 등록한 사람과 다를 수 있다(상담원 대리 접수 등).
/// 등록한 사람(최초 상태 이벤트의 행위자)은 바디로 받지 않고 현재 로그인 사용자로 기록한다.
/// </summary>
public class CreateTicketRequest
{
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public int RequesterId { get; set; }
    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }

    /// <summary>
    /// 생성과 동시에 지정할 담당자. 생략 가능. 티켓과 같은 SaveChanges로 저장된다.
    /// IsPrimary=true인 첫 항목이 대표 담당자가 되고, 아무도 표시하지 않았으면 첫 항목이 대표가 된다.
    /// </summary>
    public List<AddAssigneeRequest>? Assignees { get; set; }

    /// <summary>
    /// 생성과 동시에 지정할 참조자. 생략 가능. 티켓과 같은 SaveChanges로 저장된다.
    /// Assignees에도 있는 사용자는 담당자로만 저장한다(담당자이면서 참조자일 수 없음).
    /// </summary>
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
