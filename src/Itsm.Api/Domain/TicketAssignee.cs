namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 - 담당자 N:M 조인 엔티티 (복합키: TicketId + UserId).
/// IsPrimary 플래그로 목록 뷰의 대표 아바타를 결정한다.
/// </summary>
public class TicketAssignee
{
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public DateTime AssignedAt { get; set; }
    public bool IsPrimary { get; set; }
}
