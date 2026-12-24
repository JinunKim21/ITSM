using Itsm.Api.Shared.Localization;
using Itsm.Api.Shared;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.SavedViews;

public class SavedViewService : ISavedViewService
{
    private readonly AppDbContext _db;

    public SavedViewService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<SavedViewDto>> GetSavedViewsAsync(int ownerUserId, CancellationToken ct = default)
    {
        var views = await _db.SavedViews.AsNoTracking()
            .Where(v => v.OwnerUserId == ownerUserId)
            .OrderByDescending(v => v.CreatedAt).ToListAsync(ct);
        return views.Select(MapToDto).ToList();
    }

    public async Task<ServiceResult<SavedViewDto>> CreateSavedViewAsync(int ownerUserId, CreateSavedViewRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ServiceResult<SavedViewDto>.Fail(Messages.ViewNameRequired);
        if (string.IsNullOrWhiteSpace(request.FiltersJson))
            return ServiceResult<SavedViewDto>.Fail(Messages.ViewFiltersRequired);
        if (request.Name.Trim().Length > InputLimits.SavedViewName)
            return ServiceResult<SavedViewDto>.Fail(Messages.ViewNameTooLong(InputLimits.SavedViewName));
        if (request.FiltersJson.Length > InputLimits.SavedViewFilters)
            return ServiceResult<SavedViewDto>.Fail(Messages.ViewFiltersTooLong(InputLimits.SavedViewFilters));

        var view = new SavedView
        {
            Name = request.Name.Trim(),
            OwnerUserId = ownerUserId,
            FiltersJson = request.FiltersJson,
            CreatedAt = DateTime.UtcNow
        };

        _db.SavedViews.Add(view);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<SavedViewDto>.Success(MapToDto(view));
    }

    public async Task<ServiceResult<bool>> DeleteSavedViewAsync(int ownerUserId, int viewId, CancellationToken ct = default)
    {
        var view = await _db.SavedViews.SingleOrDefaultAsync(v => v.Id == viewId && v.OwnerUserId == ownerUserId, ct);
        if (view == null)
            return ServiceResult<bool>.Fail(Messages.SavedViewNotFound, ServiceErrorType.NotFound);

        _db.SavedViews.Remove(view);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Success(true);
    }

    private static SavedViewDto MapToDto(SavedView v) => new()
    {
        Id = v.Id,
        Name = v.Name,
        OwnerUserId = v.OwnerUserId,
        FiltersJson = v.FiltersJson,
        CreatedAt = v.CreatedAt
    };
}
