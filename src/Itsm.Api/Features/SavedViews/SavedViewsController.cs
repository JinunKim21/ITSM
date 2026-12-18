using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.SavedViews;

/// <summary>
/// 저장된 뷰(필터/그룹/정렬 프리셋). 항상 현재 로그인 사용자 본인의 뷰만 조회·생성·삭제한다.
/// </summary>
[Route("api/saved-views")]
public class SavedViewsController : ApiControllerBase
{
    private readonly ISavedViewService _savedViewService;

    public SavedViewsController(ISavedViewService savedViewService)
    {
        _savedViewService = savedViewService;
    }

    // GET /api/saved-views — 내 저장된 뷰
    [HttpGet]
    public async Task<ActionResult<List<SavedViewDto>>> GetSavedViews(CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        return Ok(await _savedViewService.GetSavedViewsAsync(me.Id, ct));
    }

    // POST /api/saved-views
    [HttpPost]
    public async Task<ActionResult<SavedViewDto>> CreateSavedView([FromBody] CreateSavedViewRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _savedViewService.CreateSavedViewAsync(me.Id, request, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        return CreatedAtAction(nameof(GetSavedViews), null, result.Value);
    }

    // DELETE /api/saved-views/{id} — 본인 뷰만. 없거나 남의 뷰면 404
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteSavedView(int id, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var result = await _savedViewService.DeleteSavedViewAsync(me.Id, id, ct);
        if (!result.Succeeded)
            return ToErrorResult(result.ErrorType, result.Error!);

        return NoContent();
    }
}
