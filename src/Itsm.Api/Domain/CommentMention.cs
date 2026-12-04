namespace Itsm.Api.Domain;

/// <summary>댓글 내 @멘션 대상 사용자 (복합키: CommentId + MentionedUserId).</summary>
public class CommentMention
{
    public int CommentId { get; set; }
    public TicketComment Comment { get; set; } = null!;

    public int MentionedUserId { get; set; }
    public User MentionedUser { get; set; } = null!;
}
