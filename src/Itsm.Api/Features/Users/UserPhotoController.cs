using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Users;

/// <summary>
/// 사용자 사진 — 화면의 아바타(<c>shared/components/UserAvatar.tsx</c>)가 &lt;img src&gt;로 부른다.
/// 사진이 없으면 404이고, 화면은 이름 첫 글자를 보여 준다. 로그인 사용자 누구나(전역 로그인 필수 정책).
/// </summary>
[Route("api/users")]
public class UserPhotoController : ApiControllerBase
{
    private readonly IUserPhotoService _photos;

    public UserPhotoController(IUserPhotoService photos) => _photos = photos;

    // GET /api/users/{userId}/photo
    [HttpGet("{userId:int}/photo")]
    public async Task<IActionResult> GetPhoto(int userId, CancellationToken ct)
    {
        var photo = await _photos.GetAsync(userId, ct);

        // 브라우저 기억: 사진은 1시간, "사진 없음"(404)은 5분 — 아바타가 나올 때마다 다시 묻지 않되,
        // 사진을 처음 올린 사람은 금방 보이게.
        if (photo == null)
        {
            Response.Headers.CacheControl = "private, max-age=300";
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(photo.Content, photo.ContentType);
    }
}
