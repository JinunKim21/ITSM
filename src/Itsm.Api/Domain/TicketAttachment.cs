namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 첨부파일 메타데이터. 파일 내용은 DB가 아니라 IAttachmentStorage(지금은 서버 로컬 폴더)에 있고,
/// 여기에는 그 저장소에서 찾을 키(StorageKey)만 둔다. Azure Blob으로 바꿔도 이 테이블은 그대로다.
/// </summary>
public class TicketAttachment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    /// <summary>사용자가 올린 원래 파일 이름(경로 제거). 내려받을 때 이 이름으로 준다.</summary>
    public string FileName { get; set; } = null!;

    /// <summary>저장소 안의 위치("{ticketId}/{guid}"). 파일 이름과 무관하게 서버가 만든다.</summary>
    public string StorageKey { get; set; } = null!;

    /// <summary>확장자로 서버가 정한 MIME 형식(클라이언트가 보낸 값은 믿지 않음).</summary>
    public string ContentType { get; set; } = null!;

    public long SizeBytes { get; set; }

    public int UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;

    public DateTime UploadedAt { get; set; }
}
