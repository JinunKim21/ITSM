namespace Itsm.Api.Domain;

/// <summary>
/// 카테고리별 SLA 정책(해결 목표 시간, 자동 종료 기한). 카테고리당 1행이다.
/// 카테고리가 추가될 때 기본값으로 같이 만들어진다(Features/Classification).
/// 2026-12-21: 유형(Type) × 우선순위 → 카테고리 × 우선순위 → 카테고리만(우선순위·최초 응답 시간 제거, 사용자 결정).
/// </summary>
public class SlaPolicy
{
    public int Id { get; set; }

    public int CategoryId { get; set; }
    public TicketCategory Category { get; set; } = null!;

    public int ResolutionHours { get; set; }

    /// <summary>Resolved 이후 이 일수가 지나면 자동으로 Closed 처리 (Phase 3의 BackgroundService가 사용).</summary>
    public int AutoCloseDaysAfterResolved { get; set; }

    /// <summary>새 카테고리에 만들어 넣는 기본값(해결 72시간, 해결 후 3일 자동 종료).</summary>
    public static SlaPolicy Default() => new() { ResolutionHours = 72, AutoCloseDaysAfterResolved = 3 };
}
