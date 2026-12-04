using Itsm.Api.Contracts;
using Itsm.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Controllers;

/// <summary>
/// 저장된 뷰(필터/그룹/정렬 프리셋) CRUD. TODO(인증 연동 전): 지금은 OwnerUserId를 쿼리/바디로
/// 직접 받는다 — 인증이 붙으면 ClaimsPrincipal에서 유도해야 한다.
/// </summary>
[ApiController]
[Route("api/saved-views")]
public class SavedViewsController : ControllerBase
{
    private readonly ISavedViewService _savedViewService;

    public SavedViewsController(ISavedViewService savedViewService)
    {
        _savedViewService = savedViewService;
    }

    // GET /api/saved-views?ownerUserId=
    [HttpGet]
    public async Task<ActionResult<List<SavedViewDto>>> GetSavedViews([FromQuery] int? ownerUserId, CancellationToken ct)
    {
        var views = await _savedViewService.GetSavedViewsAsync(ownerUserId, ct);
        return Ok(views);
    }

    // POST /api/saved-views
    [HttpPost]
    public async Task<ActionResult<SavedViewDto>> CreateSavedView([FromBody] CreateSavedViewRequest request, CancellationToken ct)
    {
        var result = await _savedViewService.CreateSavedViewAsync(request, ct);
        if (!result.Succeeded)
        {
            return result.ErrorType == ServiceErrorType.NotFound
                ? NotFound(new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return CreatedAtAction(nameof(GetSavedViews), new { ownerUserId = result.Value!.OwnerUserId }, result.Value);
    }
}
