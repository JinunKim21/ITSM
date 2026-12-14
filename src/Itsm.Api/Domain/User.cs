namespace Itsm.Api.Domain;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;

    // TODO: Entra ID 실제 인증 연동은 범위 밖. 지금은 nullable 필드만 준비해둔다.
    public string? EntraObjectId { get; set; }

    /// <summary>
    /// 관리자 여부. 관리자 페이지(/admin)와 /api/admin/** API에 접근할 수 있다.
    /// 티켓마다 정해지는 역할(요청자·담당자·참조자)과 별개인 유일한 전역 권한이다.
    /// 관리자가 한 명도 없을 때만 Admin:BootstrapEmails의 사용자가 기동 시 자동으로 관리자가 된다(Features/Admin/AdminBootstrap).
    /// </summary>
    public bool IsAdmin { get; set; }
}
