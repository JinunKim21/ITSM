using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Me;

public class MeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;

    /// <summary>관리자 여부 — 프론트가 관리자 메뉴를 보여줄지 정한다(실제 권한 확인은 서버의 [AdminOnly]).</summary>
    public bool IsAdmin { get; set; }

    /// <summary>저장된 시간대(IANA). 프론트가 브라우저 시간대와 다르면 PUT /api/me/timezone으로 갱신한다.</summary>
    public string? TimeZone { get; set; }

    /// <summary>저장된 언어("ko"/"en"). 있으면 프론트가 그 언어로 화면을 연다(다른 PC에서도 같은 언어).</summary>
    public string? Locale { get; set; }
}

public class UpdateTimeZoneRequest
{
    public string TimeZone { get; set; } = "";
}

public class UpdateLocaleRequest
{
    public string Locale { get; set; } = "";
}

/// <summary>현재 로그인 사용자 정보. 프론트가 "나"를 표시하거나 요청자를 보여줄 때 쓴다.</summary>
[Route("api/me")]
public class MeController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public MeController(AppDbContext db) => _db = db;

    // GET /api/me
    [HttpGet]
    public async Task<ActionResult<MeDto>> GetMe(CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user == null) return UnauthorizedUser();

        return Ok(new MeDto
        {
            Id = user.Id, Name = user.Name, Email = user.Email, Department = user.Department,
            IsAdmin = user.IsAdmin, TimeZone = user.TimeZone, Locale = user.Locale,
        });
    }

    // PUT /api/me/timezone { timeZone: "America/New_York" }
    // 화면이 브라우저(PC) 시간대를 보내 저장한다. 알림 메일 시각을 받는 사람 시간대로 쓰기 위한 것.
    [HttpPut("timezone")]
    public async Task<IActionResult> UpdateTimeZone(UpdateTimeZoneRequest request, CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user == null) return UnauthorizedUser();

        var id = request.TimeZone?.Trim();
        if (string.IsNullOrEmpty(id) || id.Length > 64 || TimeZones.Find(id) == null)
            return BadRequest(new { message = Messages.UnknownTimeZone });

        if (user.TimeZone != id)
        {
            user.TimeZone = id; // ICurrentUser가 같은 DbContext로 읽은(추적 중인) 엔티티
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    // PUT /api/me/locale { locale: "en" }
    // 화면에서 고른 언어(처음엔 브라우저 언어)를 저장한다. 다른 PC에서도 같은 언어로 열고, 알림 메일 언어에 쓴다.
    [HttpPut("locale")]
    public async Task<IActionResult> UpdateLocale(UpdateLocaleRequest request, CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user == null) return UnauthorizedUser();

        var locale = request.Locale?.Trim().ToLowerInvariant();
        if (locale == null || !SupportedLocales.All.Contains(locale))
            return BadRequest(new { message = Messages.UnsupportedLocale });

        if (user.Locale != locale)
        {
            user.Locale = locale;
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }
}
