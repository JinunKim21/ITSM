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

    public async Task<List<SavedViewDto>> GetSavedViewsAsync(int? ownerUserId, CancellationToken ct = default)
    {
        var query = _db.SavedViews.AsNoTracking().AsQueryable();
        if (ownerUserId is int id)
            query = query.Where(v => v.OwnerUserId == id);

        var views = await query.OrderByDescending(v => v.CreatedAt).ToListAsync(ct);
        return views.Select(MapToDto).ToList();
    }

    public async Task<ServiceResult<SavedViewDto>> CreateSavedViewAsync(CreateSavedViewRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ServiceResult<SavedViewDto>.Fail("Name은 필수입니다.");
        if (string.IsNullOrWhiteSpace(request.FiltersJson))
            return ServiceResult<SavedViewDto>.Fail("FiltersJson은 필수입니다.");

        var ownerExists = await _db.Users.AnyAsync(u => u.Id == request.OwnerUserId, ct);
        if (!ownerExists)
            return ServiceResult<SavedViewDto>.Fail($"OwnerUserId {request.OwnerUserId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var view = new SavedView
        {
            Name = request.Name.Trim(),
            OwnerUserId = request.OwnerUserId,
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
