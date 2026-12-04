using Itsm.Api.Domain;

namespace Itsm.Api.Features.Observers;

public class ObserverDto
{
    public int UserId { get; set; }
    public string Name { get; set; } = null!;
    public string Department { get; set; } = null!;
    public DateTime AddedAt { get; set; }

    /// <summary>User가 Include된 TicketObserver에서 변환.</summary>
    public static ObserverDto From(TicketObserver o) => new()
    {
        UserId = o.UserId,
        Name = o.User.Name,
        Department = o.User.Department,
        AddedAt = o.AddedAt
    };
}

/// <summary>
/// POST /api/tickets/{id}/observers 요청 본문.
/// 이미 참조자인 사용자를 다시 보내면 아무것도 바꾸지 않고 성공으로 응답한다(멱등).
/// 해당 사용자가 이미 이 티켓의 담당자라면 409.
/// </summary>
public class AddObserverRequest
{
    public int UserId { get; set; }
}
