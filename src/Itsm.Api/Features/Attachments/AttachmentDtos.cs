using Itsm.Api.Domain;

namespace Itsm.Api.Features.Attachments;

/// <summary>상세 DTO(TicketDetailDto.Attachments)에 들어가는 첨부파일 하나. 내려받기는 GET .../attachments/{id}/download.</summary>
public class AttachmentDto
{
    public int Id { get; set; }
    public string FileName { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public long SizeBytes { get; set; }
    public int UploadedById { get; set; }
    public string UploadedByName { get; set; } = null!;
    public DateTime UploadedAt { get; set; }

    /// <summary>현재 사용자가 지울 수 있는지(올린 사람·담당자·관리자). 화면의 삭제 버튼 표시용 — 서버도 다시 검사한다.</summary>
    public bool CanDelete { get; set; }

    public static AttachmentDto From(TicketAttachment a, bool canDelete) => new()
    {
        Id = a.Id,
        FileName = a.FileName,
        ContentType = a.ContentType,
        SizeBytes = a.SizeBytes,
        UploadedById = a.UploadedById,
        UploadedByName = a.UploadedBy.Name,
        UploadedAt = a.UploadedAt,
        CanDelete = canDelete,
    };
}

/// <summary>서비스에 넘기는 업로드 파일 하나(IFormFile과 분리해 테스트하기 쉽게).</summary>
public sealed record AttachmentUpload(string FileName, long Length, Func<Stream> OpenReadStream);

/// <summary>내려받기 결과. 호출자가 Content를 닫는다(FileStreamResult가 닫아 줌).</summary>
public sealed record AttachmentDownload(string FileName, string ContentType, Stream Content);
