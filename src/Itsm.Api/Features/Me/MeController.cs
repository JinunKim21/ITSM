using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Me;

public class MeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;
}

/// <summary>현재 로그인 사용자 정보. 프론트가 "나"를 표시하거나 요청자를 보여줄 때 쓴다.</summary>
[Route("api/me")]
public class MeController : ApiControllerBase
{
    // GET /api/me
    [HttpGet]
    public async Task<ActionResult<MeDto>> GetMe(CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user == null) return UnauthorizedUser();

        return Ok(new MeDto { Id = user.Id, Name = user.Name, Email = user.Email, Department = user.Department });
    }
}
