using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Comments;

/// <summary>댓글 조회/작성(공개 댓글·내부 메모, @멘션).</summary>
public interface ICommentService
{
    /// <summary>티켓이 없으면 null.</summary>
    Task<List<CommentDto>?> GetCommentsAsync(int ticketId, CancellationToken ct = default);

    /// <param name="authorId">작성자 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, int authorId, CreateCommentRequest request, CancellationToken ct = default);
}

public class CommentService : ICommentService
{
    private readonly AppDbContext _db;

    public CommentService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<CommentDto>?> GetCommentsAsync(int ticketId, CancellationToken ct = default)
    {
        if (!await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct))
            return null;

        var comments = await _db.TicketComments
            .Where(c => c.TicketId == ticketId)
            .Include(c => c.Author)
            .Include(c => c.Mentions)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        return comments.Select(CommentDto.From).ToList();
    }

    public async Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, int authorId, CreateCommentRequest request, CancellationToken ct = default)
    {
        var ticketExists = await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct);
        if (!ticketExists)
            return ServiceResult<CommentDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        if (string.IsNullOrWhiteSpace(request.Body))
            return ServiceResult<CommentDto>.Fail("Body는 비워둘 수 없습니다.");

        var mentionIds = request.MentionedUserIds?.Distinct().ToList() ?? [];
        if (mentionIds.Count > 0)
        {
            var validCount = await _db.Users.CountAsync(u => mentionIds.Contains(u.Id), ct);
            if (validCount != mentionIds.Count)
                return ServiceResult<CommentDto>.Fail("MentionedUserIds에 존재하지 않는 사용자가 포함되어 있습니다.");
        }

        var author = await _db.Users.FindAsync([authorId], ct);
        if (author == null)
            return ServiceResult<CommentDto>.Fail($"작성자 UserId {authorId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var comment = new TicketComment
        {
            TicketId = ticketId,
            AuthorId = authorId,
            Body = request.Body,
            IsInternal = request.IsInternal,
            CreatedAt = DateTime.UtcNow
        };
        _db.TicketComments.Add(comment);
        await _db.SaveChangesAsync(ct);

        foreach (var mentionedUserId in mentionIds)
            _db.CommentMentions.Add(new CommentMention { CommentId = comment.Id, MentionedUserId = mentionedUserId });

        if (mentionIds.Count > 0)
            await _db.SaveChangesAsync(ct);

        // TODO(Teams 연동은 범위 밖): @멘션 대상에게 Teams 알림을 보내는 훅은 여기 추가될 예정.

        return ServiceResult<CommentDto>.Success(new CommentDto
        {
            Id = comment.Id,
            TicketId = comment.TicketId,
            AuthorId = comment.AuthorId,
            AuthorName = author.Name,
            Body = comment.Body,
            IsInternal = comment.IsInternal,
            CreatedAt = comment.CreatedAt,
            MentionedUserIds = mentionIds
        });
    }
}
