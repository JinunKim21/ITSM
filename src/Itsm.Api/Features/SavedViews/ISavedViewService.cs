using Itsm.Api.Shared;

namespace Itsm.Api.Features.SavedViews;

/// <summary>저장된 뷰(필터/그룹/정렬 프리셋) CRUD. 스캐폴딩 범위에서는 최소 기능만 제공.</summary>
public interface ISavedViewService
{
    /// <summary>ownerUserId(= 현재 로그인 사용자)의 저장된 뷰만 반환.</summary>
    Task<List<SavedViewDto>> GetSavedViewsAsync(int ownerUserId, CancellationToken ct = default);

    /// <param name="ownerUserId">소유자 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    Task<ServiceResult<SavedViewDto>> CreateSavedViewAsync(int ownerUserId, CreateSavedViewRequest request, CancellationToken ct = default);

    /// <summary>본인 뷰만 삭제. 없거나 남의 뷰면 NotFound(남의 뷰가 있는지도 알려주지 않음).</summary>
    Task<ServiceResult<bool>> DeleteSavedViewAsync(int ownerUserId, int viewId, CancellationToken ct = default);
}
