using Itsm.Api.Domain;

namespace Itsm.Api.Features.StatusWorkflow;

/// <summary>
/// PATCH /api/tickets/{id}/status 요청 본문.
/// Status: 목표 상태. 현재 상태와 같은 값을 보내면 "실제 상태 전이 없이 PingPongReason만 변경"하는
/// 요청으로 처리한다(StatusTransitions 검증을 건너뜀) — 설계 판단은 CLAUDE.md "결정 기록" 참고.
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
