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
            return ServiceResult<SavedViewDto>.Fail("Name은 필수입니다.");
        if (string.IsNullOrWhiteSpace(request.FiltersJson))
            return ServiceResult<SavedViewDto>.Fail("FiltersJson은 필수입니다.");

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

    private static SavedViewDto MapToDto(SavedView v) => new()
    {
        Id = v.Id,
        Name = v.Name,
        OwnerUserId = v.OwnerUserId,
        FiltersJson = v.FiltersJson,
        CreatedAt = v.CreatedAt
    };
}
