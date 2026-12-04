namespace Itsm.Api.Contracts;

public class CommentDto
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = null!;
    public string Body { get; set; } = null!;
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<int> MentionedUserIds { get; set; } = new();
}

/// <summary>
/// POST /api/tickets/{id}/comments 요청 본문.
/// AuthorId: TODO(Entra ID 인증 연동 전) — 지금은 인증 컨텍스트가 없어 요청자가 직접 작성자를 지정한다.
/// 인증이 붙으면 이 필드는 제거하고 ClaimsPrincipal에서 유도해야 한다.
/// </summary>
public class CreateCommentRequest
{
    public int AuthorId { get; set; }
    public string Body { get; set; } = null!;
    public bool IsInternal { get; set; }
    public List<int>? MentionedUserIds { get; set; }
}
