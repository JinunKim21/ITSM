namespace Itsm.Api.Domain;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;

    /// <summary>소속 회사(법인) 이름. 회사 디렉터리의 companyName 그대로이며, 디렉터리에 없거나 아직 확인하지 않았으면 빈 값.</summary>
    public string Company { get; set; } = "";

    // TODO: Entra ID 실제 인증 연동은 범위 밖. 지금은 nullable 필드만 준비해둔다.
    public string? EntraObjectId { get; set; }

    /// <summary>
    /// 관리자 여부. 관리자 페이지(/admin)와 /api/admin/** API에 접근할 수 있다.
    /// 티켓마다 정해지는 역할(요청자·담당자·참조자)과 별개인 유일한 전역 권한이다.
    /// 관리자가 한 명도 없을 때만 Admin:BootstrapEmails의 사용자가 기동 시 자동으로 관리자가 된다(Features/Admin/AdminBootstrap).
    /// </summary>
    public bool IsAdmin { get; set; }

    /// <summary>
    /// 사용자의 시간대(IANA, 예: "Asia/Seoul", "America/New_York"). 화면을 열 때 브라우저(PC) 시간대로 자동 저장된다(PUT /api/me/timezone).
    /// 서버가 시각을 문자열로 만드는 곳(알림 메일 등)에서 쓴다. 한 번도 접속하지 않았으면 null → Notifications:TimeZone 기본값.
    /// </summary>
    public string? TimeZone { get; set; }

    /// <summary>
    /// 화면·알림 언어("ko", "en"). 화면에서 언어를 고르면 저장되고, 처음 접속할 땐 브라우저 언어로 자동 저장된다(PUT /api/me/locale).
    /// 알림 메일 언어에 쓴다. null이면 기본(한국어).
    /// </summary>
    public string? Locale { get; set; }
}
