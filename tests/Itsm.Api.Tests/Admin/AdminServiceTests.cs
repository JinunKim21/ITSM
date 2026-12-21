using Itsm.Api.Domain;
using Itsm.Api.Features.Admin;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Admin;

/// <summary>관리자 페이지: 첫 관리자 지정, 관리자 지정/해제, SLA 정책·전역 설정 수정과 변경 이력.</summary>
[Collection(SqlServerCollection.Name)]
public class AdminServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public AdminServiceTests(SqlServerTestDatabase db) => _db = db;

    /// <summary>같은 DB를 다른 테스트와 공유하므로, 관리자 수에 기대는 테스트는 먼저 전원을 비관리자로 돌린다.</summary>
    private async Task<List<int>> ResetAdminsAsync()
    {
        await using var db = _db.CreateContext();
        await db.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.IsAdmin, false));
        return await db.Users.OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
    }

    [Fact]
    public async Task 관리자가_없을_때만_부트스트랩_이메일_사용자가_관리자가_된다()
    {
        var users = await ResetAdminsAsync();
        await using var db = _db.CreateContext();
        var first = await db.Users.SingleAsync(u => u.Id == users[0]);
        var second = await db.Users.SingleAsync(u => u.Id == users[1]);

        Assert.Equal(1, await AdminBootstrap.EnsureAdminAsync(db, [first.Email, "nobody@example.com"]));
        Assert.True((await db.Users.AsNoTracking().SingleAsync(u => u.Id == first.Id)).IsAdmin);

        // 이미 관리자가 있으면 목록에 있어도 추가로 지정하지 않는다(해제한 사람이 재시작으로 되살아나지 않게).
        Assert.Equal(0, await AdminBootstrap.EnsureAdminAsync(db, [second.Email]));
        Assert.False((await db.Users.AsNoTracking().SingleAsync(u => u.Id == second.Id)).IsAdmin);
    }

    [Fact]
    public async Task 마지막_관리자는_해제할_수_없다()
    {
        var users = await ResetAdminsAsync();
        var (a, b) = (users[0], users[1]);
        await using var db = _db.CreateContext();
        var service = new AdminService(db);

        Assert.True((await service.SetUserAdminAsync(a, true, a)).Succeeded);

        var removeLast = await service.SetUserAdminAsync(a, false, a);
        Assert.False(removeLast.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, removeLast.ErrorType);

        Assert.True((await service.SetUserAdminAsync(b, true, a)).Succeeded);
        Assert.True((await service.SetUserAdminAsync(a, false, b)).Succeeded);

        var admins = await db.Users.AsNoTracking().Where(u => u.IsAdmin).Select(u => u.Id).ToListAsync();
        Assert.Equal([b], admins);
    }

    [Fact]
    public async Task 관리자_지정은_멱등이고_바뀐_경우에만_이력이_남는다()
    {
        var users = await ResetAdminsAsync();
        var (a, b) = (users[0], users[2]);
        await using var db = _db.CreateContext();
        var service = new AdminService(db);
        var email = await db.Users.Where(u => u.Id == b).Select(u => u.Email).SingleAsync();

        await service.SetUserAdminAsync(a, true, a);
        var before = await db.SettingChangeLogs.CountAsync(l => l.Category == SettingChangeCategory.UserAdmin && l.Target == email);

        await service.SetUserAdminAsync(b, true, a);
        await service.SetUserAdminAsync(b, true, a); // 변경 없음

        var logs = await db.SettingChangeLogs.AsNoTracking()
            .Where(l => l.Category == SettingChangeCategory.UserAdmin && l.Target == email)
            .ToListAsync();
        Assert.Equal(before + 1, logs.Count);
        var last = logs.OrderBy(l => l.Id).Last();
        Assert.Equal(("false", "true", a), (last.OldValue, last.NewValue, last.ChangedById));
    }

    [Fact]
    public async Task SLA_정책은_바뀐_필드만_이력에_남는다()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var service = new AdminService(db);
        var policy = await db.SlaPolicies.AsNoTracking()
            .SingleAsync(p => p.Category.Name == "Interface Error" && p.Priority == TicketPriority.Urgent);

        var result = await service.UpdateSlaPolicyAsync(policy.Id, new UpdateSlaPolicyRequest
        {
            FirstResponseHours = policy.FirstResponseHours,             // 그대로
            ResolutionHours = policy.ResolutionHours + 6,
            AutoCloseDaysAfterResolved = policy.AutoCloseDaysAfterResolved + 2
        }, actor);

        Assert.True(result.Succeeded);
        Assert.Equal(policy.ResolutionHours + 6, result.Value!.ResolutionHours);

        var logs = await db.SettingChangeLogs.AsNoTracking()
            .Where(l => l.Category == SettingChangeCategory.SlaPolicy && l.Target == "Interface Error/Urgent")
            .ToListAsync();
        Assert.Equal(
            [nameof(SlaPolicy.AutoCloseDaysAfterResolved), nameof(SlaPolicy.ResolutionHours)],
            logs.Select(l => l.Field).Order());
        var resolution = logs.Single(l => l.Field == nameof(SlaPolicy.ResolutionHours));
        Assert.Equal((policy.ResolutionHours.ToString(), (policy.ResolutionHours + 6).ToString()), (resolution.OldValue, resolution.NewValue));
    }

    [Theory]
    [InlineData(0, 24, 3)]     // 최초 응답 0시간
    [InlineData(30, 24, 3)]    // 최초 응답 > 해결 목표
    [InlineData(2, 24, 0)]     // 자동 종료 0일
    [InlineData(2, 9000, 3)]   // 1년 초과
    public async Task SLA_정책_범위를_벗어나면_400이고_저장하지_않는다(int firstResponse, int resolution, int autoClose)
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var policy = await db.SlaPolicies.AsNoTracking()
            .SingleAsync(p => p.Category.Name == "System Admin Req" && p.Priority == TicketPriority.Normal);

        var result = await new AdminService(db).UpdateSlaPolicyAsync(policy.Id, new UpdateSlaPolicyRequest
        {
            FirstResponseHours = firstResponse,
            ResolutionHours = resolution,
            AutoCloseDaysAfterResolved = autoClose
        }, actor);

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.BadRequest, result.ErrorType);
        var after = await db.SlaPolicies.AsNoTracking().SingleAsync(p => p.Id == policy.Id);
        Assert.Equal(policy.ResolutionHours, after.ResolutionHours);
    }

    [Fact]
    public async Task 전역_설정은_바꾸기_전엔_기본값이고_바꾸면_새_값을_읽는다()
    {
        var actor = await _db.AnyUserIdAsync();
        await using var db = _db.CreateContext();
        var service = new AdminService(db);
        var key = AppSettingDefinitions.AutoCloseIntervalMinutes;
        var definition = AppSettingDefinitions.Find(key)!;
        await db.AppSettings.Where(s => s.Key == key).ExecuteDeleteAsync();

        Assert.Equal(definition.DefaultValue, await new AppSettings(db).GetIntAsync(key));
        var listed = (await service.GetSettingsAsync()).Single(s => s.Key == key);
        Assert.Null(listed.UpdatedAt);

        var tooSmall = await service.UpdateSettingAsync(key, new UpdateAppSettingRequest { Value = definition.Min - 1 }, actor);
        Assert.Equal(ServiceErrorType.BadRequest, tooSmall.ErrorType);

        var updated = await service.UpdateSettingAsync(key, new UpdateAppSettingRequest { Value = 15 }, actor);
        Assert.True(updated.Succeeded);
        Assert.Equal(15, updated.Value!.Value);
        Assert.NotNull(updated.Value.UpdatedByName);
        Assert.Equal(15, await new AppSettings(db).GetIntAsync(key));

        var log = await db.SettingChangeLogs.AsNoTracking()
            .Where(l => l.Category == SettingChangeCategory.AppSetting && l.Target == key)
            .OrderByDescending(l => l.Id)
            .FirstAsync();
        Assert.Equal((definition.DefaultValue.ToString(), "15"), (log.OldValue, log.NewValue));

        var unknown = await service.UpdateSettingAsync("No.Such.Key", new UpdateAppSettingRequest { Value = 1 }, actor);
        Assert.Equal(ServiceErrorType.NotFound, unknown.ErrorType);
    }
}
