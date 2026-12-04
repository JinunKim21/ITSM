using Itsm.Api.Domain;

namespace Itsm.Api.Contracts;

public class ObserverDto
{
    public int UserId { get; set; }
    public string Name { get; set; } = null!;
    public string Department { get; set; } = null!;
    public ObserverRole Role { get; set; }
    public DateTime AddedAt { get; set; }
}

/// <summary>
/// POST /api/tickets/{id}/observers 요청 본문.
/// 이미 참조자인 사용자를 다시 보내면 Role만 갱신한다(upsert).
/// 해당 사용자가 이미 이 티켓의 담당자라면 409.
/// </summary>
public class AddObserverRequest
{
    public int UserId { get; set; }
    public ObserverRole Role { get; set; } = ObserverRole.Cc;
}
