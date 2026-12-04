namespace Itsm.Api.Domain;

public enum TicketType
{
    Hardware,
    Account,
    Software,
    Network
}

public enum TicketPriority
{
    Normal,
    Urgent
}

public enum TicketStatus
{
    Received,
    Triage,
    InProgress,
    Resolved,
    Reopened,
    Closed
}

/// <summary>
/// 처리중(InProgress) 상태에서 SLA 타이머를 일시 정지시키는 지연 사유("핑퐁" 상태).
/// 설정/해제 시마다 TicketStatusEvent에 IsSlaPauseEvent=true로 기록되며,
/// 누적 정지 시간은 컬럼 캐싱 없이 그 이벤트 로그로부터 매번 계산한다
/// (TicketService.CalculatePausedDuration, Phase 3에서 구현 예정).
/// </summary>
public enum PingPongReason
{
    UserReply,
    VendorCheck,
    ConditionChange,
    Question
}
