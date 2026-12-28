using Itsm.Api.Features.Notifications;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Comments;

[Route("api/tickets")]
public class CommentsController : ApiControllerBase
{
    private readonly ICommentService _comments;
    private readonly ITicketNotificationService _notifications;

    public CommentsController(ICommentService comments, ITicketNotificationService notifications)
    {
        _comments = comments;
        _notifications = notifications;
    }

    // GET /api/tickets/{id}/comments
    [HttpGet("{id:int}/comments")]
    public async Task<ActionResult<List<CommentDto>>> GetComments(int id, CancellationToken ct)
    {
        // 로그인 사용자가 없으면 공개 댓글만 (내부 메모는 이 티켓 담당자에게만 보인다).
        var me = await GetCurrentUserAsync(ct);
        var comments = await _comments.GetCommentsAsync(id, me?.Id, ct);
        return comments == null ? NotFound() : Ok(comments);
    }

    // POST /api/tickets/{id}/comments
    [HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(int id, [FromBody] CreateCommentRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _comments.AddCommentAsync(id, me.Id, request, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        // 댓글은 이미 저장됐으므로 사용자가 창을 닫아도(ct 취소) 메일은 만든다.
        await _notifications.CommentAddedAsync(result.Value!.Id, CancellationToken.None);

        return CreatedAtAction(nameof(GetComments), new { id }, result.Value);
    }
}
