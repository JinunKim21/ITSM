namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 상태 변경(및 핑퐁 사유 설정/해제) 이력. 댓글(TicketComment)과는 별도 테이블이며,
/// API 응답에서만 시간순으로 병합한다.
///
/// IsSlaPauseEvent=true인 이벤트들은 SLA 정지/재개를 나타내며, 누적 정지 시간은
/// 이 로그로부터 매번 계산한다(TicketService.CalculatePausedDuration, Phase 3).
/// 컬럼에 캐싱하지 않는다 — 감사 추적성과 재계산 가능성을 위해서다.
/// </summary>
public class TicketStatusEvent
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public TicketStatus? FromStatus { get; set; }
    public TicketStatus ToStatus { get; set; }

    /// <summary>이 이벤트가 핑퐁 사유 설정/해제를 나타내는 경우의 사유 값.</summary>
    public PingPongReason? PingPongReason { get; set; }

    /// <summary>true면 SLA 타이머 정지/재개를 나타내는 이벤트 (핑퐁 사유 설정=정지, 해제=재개).</summary>
    public bool IsSlaPauseEvent { get; set; }

    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;

    /// <summary>Reopened로 전이할 때 필수로 요구되는 사유 등. 시스템이 남긴 이벤트는 한국어 문장(감사 기록용) — 화면은 SystemReason으로 번역한다.</summary>
    public string? Reason { get; set; }

    /// <summary>시스템(사람이 아님)이 남긴 이벤트의 사유 코드. 화면이 이 코드로 사용자 언어에 맞게 표시한다. 사람이 입력한 사유면 null.</summary>
    public SystemReason? SystemReason { get; set; }

    /// <summary>SystemReason 문구에 들어가는 값. AutoClosed: 해결 후 경과 일수(그 시점 SLA 정책값).</summary>
    public int? SystemReasonValue { get; set; }

    public DateTime CreatedAt { get; set; }
}
