namespace Itsm.Api.Domain;

/// <summary>Type x Priority 조합별 SLA 정책 (최초 응답/해결 목표 시간, 자동 종료 기한).</summary>
public class SlaPolicy
{
    public int Id { get; set; }

    public TicketType Type { get; set; }
    public TicketPriority Priority { get; set; }

    public int FirstResponseHours { get; set; }
    public int ResolutionHours { get; set; }

    /// <summary>Resolved 이후 이 일수가 지나면 자동으로 Closed 처리 (Phase 3의 BackgroundService가 사용).</summary>
    public int AutoCloseDaysAfterResolved { get; set; }
}
