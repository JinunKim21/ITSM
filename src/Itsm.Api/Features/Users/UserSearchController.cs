using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Users;

/// <summary>
/// 요청자·담당자·참조자를 고를 때의 사람 검색. 화면 <c>features/users/UserSearchPopover.tsx</c>가 쓴다.
/// 로그인 사용자 누구나(전역 로그인 필수 정책) — 회사 디렉터리의 이름·이메일·부서는 사내 누구나 Outlook에서도 보는 정보.
/// </summary>
[Route("api/users")]
public class UserSearchController : ApiControllerBase
{
    private readonly IUserDirectoryService _service;

    public UserSearchController(IUserDirectoryService service) => _service = service;

    // GET /api/users/search?q=김진
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<UserSearchItemDto>>> Search([FromQuery] string? q, CancellationToken ct) =>
        Ok(await _service.SearchAsync(q, ct));

    // POST /api/users/directory/{entraObjectId} — 검색 결과에서 고른 디렉터리 사용자를 ITSM 사용자로(없으면 만들고) 돌려준다.
    [HttpPost("directory/{entraObjectId}")]
    public async Task<ActionResult<UserSummaryDto>> EnsureFromDirectory(string entraObjectId, CancellationToken ct) =>
        OkOrError(await _service.EnsureFromDirectoryAsync(entraObjectId, ct));
}
