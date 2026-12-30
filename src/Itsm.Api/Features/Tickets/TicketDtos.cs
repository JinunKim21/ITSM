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
    /// <summary>요청자의 지금 소속 회사(법인). 모르면 빈 문자열.</summary>
    public string RequesterCompany { get; set; } = "";

    public int SystemId { get; set; }
    public string SystemName { get; set; } = null!;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = null!;

    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public int? DuplicateOfTicketId { get; set; }

    /// <summary>
    /// 티켓 버전(Ticket.RowVersion의 base64). 필드/상태 수정 요청 때 If-Match 헤더로 그대로 돌려보낸다.
    /// 해석하지 말 것 — 같은지만 비교하는 값이다. 담당자·참조자 변경으로도 바뀐다.
    /// </summary>
    public string Version { get; set; } = null!;

    public List<AssigneeDto> Assignees { get; set; } = new();

    /// <summary>담당자가 아닌 참조자. 목록 DTO에는 노출하지 않는다.</summary>
    public List<ObserverDto> Observers { get; set; } = new();

    /// <summary>첨부 링크(추가한 순). 각 항목의 CanDelete는 현재 사용자 기준.</summary>
    public List<Itsm.Api.Features.Attachments.AttachmentDto> Attachments { get; set; } = new();

    public bool IsSlaPaused { get; set; }
    public bool IsOverdue { get; set; }

    /// <summary>SlaCalculator.CalculatePausedDurationAsync 결과 (분 단위, 소수 가능).</summary>
    public double PausedDurationMinutes { get; set; }

    /// <summary>
    /// 현재 사용자가 이 티켓의 내부 메모를 보고 쓸 수 있는지(= 이 티켓의 담당자인지).
    /// false면 Timeline에서 내부 메모가 이미 빠져 있다. 프론트는 이 값으로 내부 메모 탭과 작성 토글을 보인다.
    /// </summary>
    public bool CanViewInternalNotes { get; set; }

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

    /// <summary>요청 대상 시스템. 사용 중(IsActive)인 항목이어야 한다.</summary>
    public int SystemId { get; set; }

    /// <summary>요청 성격 카테고리. 사용 중(IsActive)인 항목이어야 한다. SLA 정책이 이 값으로 정해진다.</summary>
    public int CategoryId { get; set; }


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

    /// <summary>생성과 동시에 넣을 첨부 링크. 생략 가능. 하나라도 올바르지 않으면 티켓을 만들지 않는다. 추가한 사람 = 등록자.</summary>
    public List<Itsm.Api.Features.Attachments.AddAttachmentRequest>? Attachments { get; set; }
}

/// <summary>
/// PATCH /api/tickets/{id} — 상세 모달의 "저장" 한 번에 보내는 변경 묶음. 모든 필드는 선택적(null이면 미변경).
/// 한 트랜잭션으로 저장되므로 일부만 반영되는 일이 없고, 나중에 알림(메일·Teams)도 "저장 1번 = 알림 1건"으로 묶을 수 있다.
/// 실제로 바뀐 게 없으면 저장하지 않는다(버전·UpdatedAt 그대로).
/// </summary>
public class UpdateTicketRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    /// <summary>바꿀 때는 사용 중인 항목만. 지금 값 그대로 보내면(사용 안 함이 된 항목이어도) 변경 없음.</summary>
    public int? SystemId { get; set; }
    public int? CategoryId { get; set; }

    /// <summary>목표 상태. 현재 상태와 같으면 전이 없음. 규칙은 PATCH /status와 같다(StatusChange).</summary>
    public TicketStatus? Status { get; set; }

    /// <summary>상태 변경 사유. Reopened로 바꿀 때 필수.</summary>
    public string? StatusReason { get; set; }

    /// <summary>true일 때만 PingPongReason을 반영한다(null로 지우기와 "안 건드림"을 구분).</summary>
    public bool UpdatePingPongReason { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    /// <summary>
    /// 저장 후의 담당자 "전체 목록". null이면 담당자는 그대로, 빈 목록이면 모두 해제.
    /// 대표 담당자: IsPrimary=true인 첫 항목 → 없으면 기존 대표(남아 있으면) → 없으면 첫 항목.
    /// </summary>
    public List<AddAssigneeRequest>? Assignees { get; set; }

    /// <summary>저장 후의 참조자 "전체 목록". null이면 그대로. 담당자인 사람은 목록에 있어도 참조자로 넣지 않는다.</summary>
    public List<AddObserverRequest>? Observers { get; set; }
}
