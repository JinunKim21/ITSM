namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 첨부 링크. 파일은 ITSM에 저장하지 않고 SharePoint 등에 둔 파일의 주소만 받는다
/// (파일 열람 권한도 그쪽에서 관리).
/// </summary>
public class TicketAttachment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    /// <summary>화면에 보이는 이름. 입력하지 않으면 서버가 주소에서 찾는다(AttachmentRules.NameFromUrl).</summary>
    public string Name { get; set; } = null!;

    /// <summary>http/https 절대 주소(AttachmentRules.TryParseUrl로 검사한 값).</summary>
    public string Url { get; set; } = null!;

    public int AddedById { get; set; }
    public User AddedBy { get; set; } = null!;

    public DateTime AddedAt { get; set; }
}
