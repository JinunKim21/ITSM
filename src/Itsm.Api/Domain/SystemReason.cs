namespace Itsm.Api.Domain;

/// <summary>
/// 시스템이 상태 이벤트를 남길 때의 사유 코드(TicketStatusEvent.SystemReason).
/// 사유 문장을 DB에 한 언어로만 저장하면 다른 언어 화면에서 번역할 수 없어서 코드로 남긴다.
/// 표시 문구는 프론트 locales(comments.timeline.systemReason.*)에 있다 — 값을 추가하면 거기도 추가할 것.
/// </summary>
public enum SystemReason
{
    /// <summary>해결 후 SLA 정책의 자동 종료 기한이 지나 배치가 종료(SystemReasonValue = 일수).</summary>
    AutoClosed,

    /// <summary>InProgress를 벗어나는 전이로 걸려 있던 SLA 정지(핑퐁 사유)를 자동 해제.</summary>
    SlaPauseAutoReleased,
}
