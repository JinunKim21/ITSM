namespace Itsm.Api.Contracts;

public class AssigneeDto
{
    public int UserId { get; set; }
    public string Name { get; set; } = null!;
    public string Department { get; set; } = null!;
    public bool IsPrimary { get; set; }
    public DateTime AssignedAt { get; set; }
}

/// <summary>
/// POST /api/tickets/{id}/assignees 요청 본문.
/// IsPrimary=true로 지정하면 기존 대표 담당자는 서버에서 자동으로 강등된다(같은 트랜잭션).
/// </summary>
public class AddAssigneeRequest
{
    public int UserId { get; set; }
    public bool IsPrimary { get; set; }
}
