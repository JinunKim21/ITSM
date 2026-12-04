using Itsm.Api.Domain;

namespace Itsm.Api.Contracts;

/// <summary>게시판 목록 행 하나. 대표 담당자(IsPrimary)만 아바타로 노출하고 나머지는 개수만.</summary>
public class TicketListItemDto
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = null!;
    public string Title { get; set; } = null!;
    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    public int RequesterId { get; set; }
    public string RequesterName { get; set; } = null!;

    public AssigneeDto? PrimaryAssignee { get; set; }
    public int AssigneeCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    /// <summary>PingPongReason != null 여부를 그대로 노출 (SLA 타이머 정지 표시용).</summary>
    public bool IsSlaPaused { get; set; }

    /// <summary>
    /// SlaPolicy(Type+Priority) 기준 해결 목표 시간 대비, 정지 시간을 제외한 경과 시간이 초과했는지.
    /// 정책이 없으면 항상 false.
    /// </summary>
    public bool IsOverdue { get; set; }
}

/// <summary>티켓 상세 드로어용. 댓글+상태이력을 시간순 병합한 Timeline을 포함.</summary>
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

    /// <summary>담당자가 아닌 참조자(CC/Supervisor). 목록 DTO에는 노출하지 않는다.</summary>
    public List<ObserverDto> Observers { get; set; } = new();

    public bool IsSlaPaused { get; set; }
    public bool IsOverdue { get; set; }

    /// <summary>CalculatePausedDuration(ticketId) 결과 (분 단위, 소수 가능).</summary>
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

    /// <summary>생성과 동시에 지정할 참조자(CC/Supervisor). 생략 가능. 티켓과 같은 SaveChanges로 저장된다.</summary>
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

/// <summary>
/// PATCH /api/tickets/{id}/status 요청 본문.
/// Status: 목표 상태. 현재 상태와 같은 값을 보내면 "실제 상태 전이 없이 PingPongReason만 변경"하는
/// 요청으로 처리한다(AllowedTransitions 검증을 건너뜀) — 설계 판단은 CLAUDE.md "결정 기록" 참고.
/// PingPongReason: InProgress 상태에서만 설정 가능. null로 보내면 해제.
/// Reason: Reopened로 전이할 때 필수. 그 외에는 선택(사유 메모용).
/// ActorUserId: TODO(인증 연동 전 임시) — 이 변경을 수행한 사용자.
/// </summary>
public class UpdateTicketStatusRequest
{
    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }
    public string? Reason { get; set; }
    public int ActorUserId { get; set; }

    /// <summary>PingPongReason 필드를 이번 요청에서 실제로 건드릴지 여부. false면 기존 값을 그대로 유지.</summary>
    public bool UpdatePingPongReason { get; set; }
}

public class TicketGroupDto
{
    public string Key { get; set; } = null!;
    public string Label { get; set; } = null!;
    public int Count { get; set; }
    public List<TicketListItemDto> Items { get; set; } = new();
}

public class TicketListResponse
{
    public List<TicketGroupDto> Groups { get; set; } = new();
    public int TotalCount { get; set; }
}
