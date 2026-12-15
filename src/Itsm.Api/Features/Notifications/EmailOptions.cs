namespace Itsm.Api.Features.Notifications;

/// <summary>
/// SMTP 서버 설정(섹션 "Smtp"). 호스트·계정·비밀번호는 저장소(appsettings)에 넣지 않는다 —
/// 개발은 `dotnet user-secrets`, 운영은 환경 변수(Smtp__Host, Smtp__Password …)로 넣는다.
/// </summary>
public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 25;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";

    /// <summary>보내는 사람 주소. 비어 있으면 메일을 보내지 않는다.</summary>
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "ITSM 헬프데스크";

    /// <summary>STARTTLS 사용 여부. 지금 쓰는 사내 SMTP(25번)는 평문이라 기본 false.</summary>
    public bool UseStartTls { get; set; }
}

/// <summary>알림 설정(섹션 "Notifications").</summary>
public class NotificationOptions
{
    /// <summary>메일 본문의 "티켓 열기" 링크 앞부분(예: https://itsm.회사). 비면 링크를 넣지 않는다.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>받는 사람의 시간대(User.TimeZone)를 모를 때 쓰는 기본 시간대(IANA). 기본 한국.</summary>
    public string TimeZone { get; set; } = "Asia/Seoul";

    public EmailNotificationOptions Email { get; set; } = new();
}

public class EmailNotificationOptions
{
    /// <summary>꺼져 있으면 메일을 만들지도 않는다(기본 꺼짐).</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// 값이 있으면 모든 알림 메일을 원래 받는 사람 대신 이 주소로만 보낸다(본문에 원래 받는 사람 표시).
    /// 개발·테스트용 — 시드 사용자 주소(@company.com 등)나 실제 직원에게 테스트 메일이 가지 않게.
    /// </summary>
    public string RedirectTo { get; set; } = "";
}
