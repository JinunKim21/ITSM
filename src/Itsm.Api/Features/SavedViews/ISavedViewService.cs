using Itsm.Api.Shared;

namespace Itsm.Api.Features.SavedViews;

/// <summary>저장된 뷰(필터/그룹/정렬 프리셋) CRUD. 스캐폴딩 범위에서는 최소 기능만 제공.</summary>
public interface ISavedViewService
{
    Task<List<SavedViewDto>> GetSavedViewsAsync(int? ownerUserId, CancellationToken ct = default);

    Task<ServiceResult<SavedViewDto>> CreateSavedViewAsync(CreateSavedViewRequest request, CancellationToken ct = default);
}
