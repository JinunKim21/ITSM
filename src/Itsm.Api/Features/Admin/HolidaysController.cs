using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Admin;

/// <summary>휴일 관리 API. 관리자만 호출할 수 있다.</summary>
[Route("api/admin/holidays")]
[AdminOnly]
public class HolidaysController : ApiControllerBase
{
    private readonly IHolidayService _holidays;

    public HolidaysController(IHolidayService holidays) => _holidays = holidays;

    // GET /api/admin/holidays?year=2027 — 기본 공휴일 + 추가 휴일, 날짜순
    [HttpGet]
    public async Task<ActionResult<List<HolidayDto>>> Get([FromQuery] int year, CancellationToken ct) =>
        OkOrError(await _holidays.GetAsync(year, ct));

    // POST /api/admin/holidays
    [HttpPost]
    public async Task<ActionResult<HolidayDto>> Add([FromBody] AddHolidayRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _holidays.AddAsync(request, me.Id, ct));
    }

    // DELETE /api/admin/holidays/{id} — 추가 휴일만
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<HolidayDto>> Delete(int id, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();
        return OkOrError(await _holidays.DeleteAsync(id, me.Id, ct));
    }
}
