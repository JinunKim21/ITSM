using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Comments;

[Route("api/tickets")]
public class CommentsController : ApiControllerBase
{
    private readonly ICommentService _comments;

    public CommentsController(ICommentService comments)
    {
        _comments = comments;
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

        return CreatedAtAction(nameof(GetComments), new { id }, result.Value);
    }
}
