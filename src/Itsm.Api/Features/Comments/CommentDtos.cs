using Itsm.Api.Domain;

namespace Itsm.Api.Features.Comments;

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

    /// <summary>Author와 Mentions가 Include된 TicketComment에서 변환.</summary>
    public static CommentDto From(TicketComment c) => new()
    {
        Id = c.Id,
        TicketId = c.TicketId,
        AuthorId = c.AuthorId,
        AuthorName = c.Author.Name,
        Body = c.Body,
        IsInternal = c.IsInternal,
        CreatedAt = c.CreatedAt,
        MentionedUserIds = c.Mentions.Select(m => m.MentionedUserId).ToList()
    };
}

/// <summary>
/// POST /api/tickets/{id}/comments 요청 본문.
/// 작성자는 바디로 받지 않고 현재 로그인 사용자로 정한다.
/// </summary>
public class CreateCommentRequest
{
    public string Body { get; set; } = null!;
    public bool IsInternal { get; set; }
    public List<int>? MentionedUserIds { get; set; }
}
