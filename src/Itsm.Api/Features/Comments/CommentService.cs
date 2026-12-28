using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Comments;

/// <summary>댓글 조회/작성(공개 댓글·내부 메모, @멘션).</summary>
public interface ICommentService
{
    /// <summary>티켓이 없으면 null. viewerUserId가 이 티켓의 담당자가 아니면(null 포함) 내부 메모는 빠진다.</summary>
    Task<List<CommentDto>?> GetCommentsAsync(int ticketId, int? viewerUserId, CancellationToken ct = default);

    /// <param name="authorId">작성자 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    /// <remarks>내부 메모는 이 티켓의 담당자만 쓸 수 있고(아니면 403), 멘션도 담당자만 가능하다(아니면 400).</remarks>
    Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, int authorId, CreateCommentRequest request, CancellationToken ct = default);
}

public class CommentService : ICommentService
{
    private readonly AppDbContext _db;

    public CommentService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<CommentDto>?> GetCommentsAsync(int ticketId, int? viewerUserId, CancellationToken ct = default)
    {
        if (!await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct))
            return null;

        var assignees = await _db.TicketAssignees.Where(a => a.TicketId == ticketId).ToListAsync(ct);
        var canViewInternal = InternalNoteAccess.CanView(assignees, viewerUserId);

        var comments = await _db.TicketComments
            .Where(c => c.TicketId == ticketId)
            .Where(c => canViewInternal || !c.IsInternal)
            .Include(c => c.Author)
            .Include(c => c.Mentions)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        return comments.Select(CommentDto.From).ToList();
    }

    public async Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, int authorId, CreateCommentRequest request, CancellationToken ct = default)
    {
        var status = await _db.Tickets.Where(t => t.Id == ticketId).Select(t => (TicketStatus?)t.Status).FirstOrDefaultAsync(ct);
        if (status == null)
            return ServiceResult<CommentDto>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);
        if (status == TicketStatus.Closed)
            return ServiceResult<CommentDto>.Fail(Messages.TicketClosed);

        if (string.IsNullOrWhiteSpace(request.Body))
            return ServiceResult<CommentDto>.Fail(Messages.CommentBodyRequired);
        if (request.Body.Length > InputLimits.Comment)
            return ServiceResult<CommentDto>.Fail(Messages.CommentTooLong(InputLimits.Comment));

        var mentionIds = request.MentionedUserIds?.Distinct().ToList() ?? [];
        if (mentionIds.Count > 0)
        {
            var validCount = await _db.Users.CountAsync(u => mentionIds.Contains(u.Id), ct);
            if (validCount != mentionIds.Count)
                return ServiceResult<CommentDto>.Fail(Messages.MentionedUserNotFound);
        }

        if (request.IsInternal)
        {
            // 내부 메모 = 이 티켓 담당자들끼리의 대화 (InternalNoteAccess 참고).
            var assignees = await _db.TicketAssignees.Where(a => a.TicketId == ticketId).ToListAsync(ct);
            if (!InternalNoteAccess.CanView(assignees, authorId))
                return ServiceResult<CommentDto>.Fail(Messages.InternalNoteAssigneesOnly, ServiceErrorType.Forbidden);

            // 담당자가 아닌 사람은 멘션해도 그 메모를 볼 수 없으므로 막는다.
            if (mentionIds.Any(id => !InternalNoteAccess.CanView(assignees, id)))
                return ServiceResult<CommentDto>.Fail(Messages.InternalNoteMentionAssigneesOnly);
        }

        var author = await _db.Users.FindAsync([authorId], ct);
        if (author == null)
            return ServiceResult<CommentDto>.Fail(Messages.AuthorNotFound(authorId), ServiceErrorType.NotFound);

        var comment = new TicketComment
        {
            TicketId = ticketId,
            AuthorId = authorId,
            Body = request.Body,
            IsInternal = request.IsInternal,
            CreatedAt = DateTime.UtcNow,
            // 댓글과 한 번에 저장한다 — 댓글만 남고 멘션(과 멘션 메일)이 빠지는 일이 없게.
            Mentions = mentionIds.Select(id => new CommentMention { MentionedUserId = id }).ToList()
        };
        _db.TicketComments.Add(comment);
        await _db.SaveChangesAsync(ct);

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
