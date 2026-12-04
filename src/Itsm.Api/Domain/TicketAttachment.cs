namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 첨부파일 메타데이터. 실제 업로드/스토리지 연동(Azure Blob Storage)은 범위 밖 — TODO.
/// </summary>
public class TicketAttachment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public string FileName { get; set; } = null!;

    // TODO: Azure Blob Storage 실제 업로드 연동은 범위 밖. 지금은 URL만 저장한다.
    public string BlobUrl { get; set; } = null!;

    public long SizeBytes { get; set; }

    public int UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;

    public DateTime UploadedAt { get; set; }
}
