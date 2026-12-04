namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 - 참조자(CC/Supervisor) N:M 조인 엔티티 (복합키: TicketId + UserId).
/// TicketAssignee와 테이블을 분리한 이유: 담당자 필터/개수/그룹핑/대표 담당자 인덱스/자동종료 행위자 대체 등
/// 기존 로직이 "TicketAssignee 행 = 담당자"를 전제로 하므로, 역할 컬럼을 섞으면 그 모든 곳에 필터가 필요해진다.
/// 같은 사용자가 한 티켓의 담당자이면서 참조자일 수는 없다(TicketService에서 보장).
/// </summary>
public class TicketObserver
{
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public ObserverRole Role { get; set; }
    public DateTime AddedAt { get; set; }
}
