using Itsm.Api.Domain;

namespace Itsm.Api.Features.Attachments;

/// <summary>상세 DTO(TicketDetailDto.Attachments)에 들어가는 첨부 링크 하나.</summary>
public class AttachmentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Url { get; set; } = null!;
    public int AddedById { get; set; }
    public string AddedByName { get; set; } = null!;
    public DateTime AddedAt { get; set; }

    /// <summary>현재 사용자가 지울 수 있는지(추가한 사람·담당자·관리자). 화면의 삭제 버튼 표시용 — 서버도 다시 검사한다.</summary>
    public bool CanDelete { get; set; }

    public static AttachmentDto From(TicketAttachment a, bool canDelete) => new()
    {
        Id = a.Id,
        Name = a.Name,
        Url = a.Url,
        AddedById = a.AddedById,
        AddedByName = a.AddedBy.Name,
        AddedAt = a.AddedAt,
        CanDelete = canDelete,
    };
}

/// <summary>첨부 링크 추가 요청. Name을 비우면 주소에서 파일 이름을 찾아 쓴다.</summary>
public class AddAttachmentRequest
{
    public string? Url { get; set; }
    public string? Name { get; set; }
}
