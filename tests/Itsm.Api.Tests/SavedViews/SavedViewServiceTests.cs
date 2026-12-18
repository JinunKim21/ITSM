using Itsm.Api.Features.SavedViews;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.SavedViews;

/// <summary>저장된 뷰 삭제: 본인 뷰만 지워지고, 남의 뷰·없는 뷰는 NotFound.</summary>
[Collection(SqlServerCollection.Name)]
public class SavedViewServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public SavedViewServiceTests(SqlServerTestDatabase db) => _db = db;

    private async Task<(int Owner, int Other)> TwoUsersAsync()
    {
        await using var db = _db.CreateContext();
        var ids = await db.Users.OrderBy(u => u.Id).Select(u => u.Id).Take(2).ToListAsync();
        return (ids[0], ids[1]);
    }

    private async Task<int> CreateViewAsync(int ownerId)
    {
        await using var db = _db.CreateContext();
        var result = await new SavedViewService(db).CreateSavedViewAsync(
            ownerId, new CreateSavedViewRequest { Name = "테스트 뷰", FiltersJson = "{}" });
        return result.Value!.Id;
    }

    [Fact]
    public async Task 본인_뷰는_삭제된다()
    {
        var (owner, _) = await TwoUsersAsync();
        var viewId = await CreateViewAsync(owner);

        await using var db = _db.CreateContext();
        var result = await new SavedViewService(db).DeleteSavedViewAsync(owner, viewId);

        Assert.True(result.Succeeded);
        Assert.False(await db.SavedViews.AnyAsync(v => v.Id == viewId));
    }

    [Fact]
    public async Task 남의_뷰는_NotFound이고_그대로_남는다()
    {
        var (owner, other) = await TwoUsersAsync();
        var viewId = await CreateViewAsync(owner);

        await using var db = _db.CreateContext();
        var result = await new SavedViewService(db).DeleteSavedViewAsync(other, viewId);

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.NotFound, result.ErrorType);
        Assert.True(await db.SavedViews.AnyAsync(v => v.Id == viewId));
    }

    [Fact]
    public async Task 없는_뷰는_NotFound()
    {
        var (owner, _) = await TwoUsersAsync();

        await using var db = _db.CreateContext();
        var result = await new SavedViewService(db).DeleteSavedViewAsync(owner, int.MaxValue);

        Assert.Equal(ServiceErrorType.NotFound, result.ErrorType);
    }
}
