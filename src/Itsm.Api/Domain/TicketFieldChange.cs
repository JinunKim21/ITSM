namespace Itsm.Api.Domain;

/// <summary>
/// 제목·시스템·카테고리·담당자 변경 이력. 값 하나가 바뀔 때마다 한 행이고, 상태 변경은 TicketStatusEvent가 맡는다.
/// 상세의 활동 내역에서만 댓글·상태 이력과 시간순으로 병합한다. OldValue/NewValue는 그 시점의 이름이다.
/// </summary>
public class TicketFieldChange
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public TicketChangeField Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}

/// <summary>문자열로 저장한다. AssigneeAdded는 NewValue만, AssigneeRemoved는 OldValue만 채운다.</summary>
public enum TicketChangeField { Title, System, Category, AssigneeAdded, AssigneeRemoved, PrimaryAssignee }
