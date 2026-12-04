namespace Itsm.Api.Domain;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;

    // TODO: Entra ID 실제 인증 연동은 범위 밖. 지금은 nullable 필드만 준비해둔다.
    public string? EntraObjectId { get; set; }
}
