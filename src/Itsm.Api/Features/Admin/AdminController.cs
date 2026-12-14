using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Admin;

/// <summary>관리자 페이지 API. 전부 관리자(User.IsAdmin)만 호출할 수 있다 — 아니면 403.</summary>
[Route("api/admin")]
[AdminOnly]
public class AdminController : ApiControllerBase
{
    private readonly IAdminService _admin;

    public AdminController(IAdminService admin) => _admin = admin;

    // GET /api/admin/sla-policies
    [HttpGet("sla-policies")]
    public async Task<ActionResult<List<SlaPolicyDto>>> GetSlaPolicies(CancellationToken ct) =>
        Ok(await _admin.GetSlaPoliciesAsync(ct));

    // PUT /api/admin/sla-policies/{id}
    [HttpPut("sla-policies/{id:int}")]
    public async Task<ActionResult<SlaPolicyDto>> UpdateSlaPolicy(int id, [FromBody] UpdateSlaPolicyRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _admin.UpdateSlaPolicyAsync(id, request, me.Id, ct));
    }

    // GET /api/admin/settings
    [HttpGet("settings")]
    public async Task<ActionResult<List<AppSettingDto>>> GetSettings(CancellationToken ct) =>
        Ok(await _admin.GetSettingsAsync(ct));

    // PUT /api/admin/settings/{key}
    [HttpPut("settings/{key}")]
    public async Task<ActionResult<AppSettingDto>> UpdateSetting(string key, [FromBody] UpdateAppSettingRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _admin.UpdateSettingAsync(key, request, me.Id, ct));
    }

    // GET /api/admin/users
    [HttpGet("users")]
    public async Task<ActionResult<List<AdminUserDto>>> GetUsers(CancellationToken ct) =>
        Ok(await _admin.GetUsersAsync(ct));

    // PUT /api/admin/users/{userId}/admin — 관리자 지정/해제
    [HttpPut("users/{userId:int}/admin")]
    public async Task<ActionResult<AdminUserDto>> SetUserAdmin(int userId, [FromBody] SetUserAdminRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _admin.SetUserAdminAsync(userId, request.IsAdmin, me.Id, ct));
    }

    // GET /api/admin/change-logs?take=200 — 최신순
    [HttpGet("change-logs")]
    public async Task<ActionResult<List<SettingChangeLogDto>>> GetChangeLogs([FromQuery] int take = 200, CancellationToken ct = default) =>
        Ok(await _admin.GetChangeLogsAsync(take, ct));
}
