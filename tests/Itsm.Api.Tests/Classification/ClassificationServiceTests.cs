using Itsm.Api.Domain;
using Itsm.Api.Features.Classification;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Classification;

/// <summary>
/// 관리자가 관리하는 시스템·카테고리: 기본 목록(마이그레이션), 추가 시 SLA 정책 자동 생성,
/// 이름 중복·마지막 사용 항목 보호, 순서 변경, 변경 이력.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class ClassificationServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public ClassificationServiceTests(SqlServerTestDatabase db) => _db = db;

    [Fact]
    public async Task 마이그레이션이_기본_시스템과_카테고리와_카테고리별_SLA를_넣는다()
    {
        await using var db = _db.CreateContext();
        var all = await new ClassificationService(db).GetAllAsync();

        Assert.Equal("VTS/VKS", all.Systems[0].Name);
        Assert.Contains(all.Systems, s => s.Name == "기타");
        Assert.True(all.Systems.Count >= 9);
        Assert.Equal("Data/Query", all.Categories[0].Name);
        Assert.Contains(all.Categories, c => c.Name == "Interface Error");

        // 카테고리마다 보통·긴급 2행
        var counts = await db.SlaPolicies.GroupBy(p => p.CategoryId).Select(g => g.Count()).ToListAsync();
        Assert.All(counts, c => Assert.Equal(2, c));
        Assert.Equal(await db.TicketCategories.CountAsync(), counts.Count);
    }

    [Fact]
    public async Task 카테고리를_추가하면_SLA_정책_2행이_기본값으로_생기고_이력이_남는다()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var name = $"Cat-{Guid.NewGuid():N}"[..20];

        var result = await new ClassificationService(db).CreateAsync(ClassificationKind.Category, new SaveClassificationRequest { Name = $"  {name} " }, actor);

        Assert.True(result.Succeeded);
        Assert.Equal(name, result.Value!.Name);
        Assert.True(result.Value.IsActive);
        var policies = await db.SlaPolicies.AsNoTracking().Where(p => p.CategoryId == result.Value.Id).OrderBy(p => p.Priority).ToListAsync();
        Assert.Equal([(TicketPriority.Normal, 72), (TicketPriority.Urgent, 24)], policies.Select(p => (p.Priority, p.ResolutionHours)));
        Assert.True(await db.SettingChangeLogs.AnyAsync(l => l.Category == SettingChangeCategory.TicketCategory && l.Target == name && l.Field == "Created"));
    }

    [Fact]
    public async Task 같은_이름은_대소문자가_달라도_409()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();

        var result = await new ClassificationService(db).CreateAsync(ClassificationKind.System, new SaveClassificationRequest { Name = "sap" }, actor);

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, result.ErrorType);
    }

    [Fact]
    public async Task 사용_안_함으로_바꾼_시스템은_새_티켓에_고를_수_없지만_목록에는_남는다()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var service = new ClassificationService(db);
        var created = (await service.CreateAsync(ClassificationKind.System, new SaveClassificationRequest { Name = $"Sys-{Guid.NewGuid():N}"[..20] }, actor)).Value!;

        var off = await service.UpdateAsync(ClassificationKind.System, created.Id, new SaveClassificationRequest { Name = created.Name, IsActive = false }, actor);

        Assert.True(off.Succeeded);
        Assert.False(off.Value!.IsActive);
        var all = await service.GetAllAsync();
        Assert.Contains(all.Systems, s => s.Id == created.Id && !s.IsActive);
    }

    [Fact]
    public async Task 순서는_전체_목록을_정확히_받아야_하고_바꾸면_그대로_저장된다()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var service = new ClassificationService(db);
        var ids = (await service.GetAllAsync()).Systems.Select(s => s.Id).ToList();

        var missing = await service.ReorderAsync(ClassificationKind.System, ids.Skip(1).ToList(), actor);
        Assert.False(missing.Succeeded);

        var reversed = Enumerable.Reverse(ids).ToList();
        var result = await service.ReorderAsync(ClassificationKind.System, reversed, actor);
        Assert.True(result.Succeeded);
        Assert.Equal(reversed, (await new ClassificationService(db).GetAllAsync()).Systems.Select(s => s.Id));

        await service.ReorderAsync(ClassificationKind.System, ids, actor); // 다른 테스트를 위해 원래대로
    }
}
