namespace Itsm.Api.Domain;

/// <summary>
/// 티켓 댓글. 공개 댓글(IsInternal=false)과 내부 메모(IsInternal=true)를 구분한다.
/// 상태변경 로그(TicketStatusEvent)와는 별도 테이블이며, API 응답에서만 시간순으로 병합한다.
/// </summary>
public class TicketComment
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public string Body { get; set; } = null!;
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }

    public ICollection<CommentMention> Mentions { get; set; } = new List<CommentMention>();
}
