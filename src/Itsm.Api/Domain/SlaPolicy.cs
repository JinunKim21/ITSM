namespace Itsm.Api.Domain;

/// <summary>
/// 카테고리 × 우선순위 조합별 SLA 정책 (최초 응답/해결 목표 시간, 자동 종료 기한).
/// 카테고리가 추가될 때 보통·긴급 2행이 기본값으로 같이 만들어진다(Features/Classification).
/// 2026-12-21 전에는 유형(Type) × 우선순위였다.
/// </summary>
public class SlaPolicy
{
    public int Id { get; set; }

    public int CategoryId { get; set; }
    public TicketCategory Category { get; set; } = null!;

    public TicketPriority Priority { get; set; }

    public int FirstResponseHours { get; set; }
    public int ResolutionHours { get; set; }

    /// <summary>Resolved 이후 이 일수가 지나면 자동으로 Closed 처리 (Phase 3의 BackgroundService가 사용).</summary>
    public int AutoCloseDaysAfterResolved { get; set; }

    /// <summary>새 카테고리에 만들어 넣는 기본값(보통 8h/72h, 긴급 2h/24h, 해결 후 3일 자동 종료).</summary>
    public static SlaPolicy Default(TicketPriority priority) => priority == TicketPriority.Urgent
        ? new SlaPolicy { Priority = priority, FirstResponseHours = 2, ResolutionHours = 24, AutoCloseDaysAfterResolved = 3 }
        : new SlaPolicy { Priority = priority, FirstResponseHours = 8, ResolutionHours = 72, AutoCloseDaysAfterResolved = 3 };
}
