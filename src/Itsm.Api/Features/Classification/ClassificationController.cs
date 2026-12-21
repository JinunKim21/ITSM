using Itsm.Api.Features.Admin;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Classification;

/// <summary>
/// 티켓 분류(시스템·카테고리). 조회는 로그인 사용자 누구나(티켓 작성·필터 화면), 편집은 관리자만.
/// {kind}는 "systems" 또는 "categories".
/// </summary>
public class ClassificationController : ApiControllerBase
{
    private readonly IClassificationService _service;

    public ClassificationController(IClassificationService service) => _service = service;

    // GET /api/classifications
    [HttpGet("api/classifications")]
    public async Task<ActionResult<ClassificationsDto>> GetAll(CancellationToken ct) =>
        Ok(await _service.GetAllAsync(ct));

    // POST /api/admin/classifications/{kind}
    [AdminOnly]
    [HttpPost("api/admin/classifications/{kind}")]
    public async Task<ActionResult<ClassificationItemDto>> Create(string kind, [FromBody] SaveClassificationRequest request, CancellationToken ct)
    {
        if (ParseKind(kind) is not { } k) return NotFound();
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _service.CreateAsync(k, request, me.Id, ct));
    }

    // PUT /api/admin/classifications/{kind}/{id} — 이름 변경·사용 안 함
    [AdminOnly]
    [HttpPut("api/admin/classifications/{kind}/{id:int}")]
    public async Task<ActionResult<ClassificationItemDto>> Update(string kind, int id, [FromBody] SaveClassificationRequest request, CancellationToken ct)
    {
        if (ParseKind(kind) is not { } k) return NotFound();
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _service.UpdateAsync(k, id, request, me.Id, ct));
    }

    // PUT /api/admin/classifications/{kind}/order — { ids: [...] } 전체 목록을 원하는 순서로
    [AdminOnly]
    [HttpPut("api/admin/classifications/{kind}/order")]
    public async Task<ActionResult<List<ClassificationItemDto>>> Reorder(string kind, [FromBody] ReorderClassificationRequest request, CancellationToken ct)
    {
        if (ParseKind(kind) is not { } k) return NotFound();
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _service.ReorderAsync(k, request.Ids ?? [], me.Id, ct));
    }

    private static ClassificationKind? ParseKind(string kind) => kind.ToLowerInvariant() switch
    {
        "systems" => ClassificationKind.System,
        "categories" => ClassificationKind.Category,
        _ => null
    };
}
