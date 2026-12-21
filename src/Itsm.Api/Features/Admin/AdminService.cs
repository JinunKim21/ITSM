using Itsm.Api.Shared.Localization;
using System.Globalization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Admin;

/// <summary>
/// 관리자 페이지 기능: SLA 정책 수정, 전역 설정 수정, 관리자 지정/해제, 변경 이력 조회.
/// 값이 바뀔 때마다 SettingChangeLog에 한 행씩 남기고, 변경과 이력은 같은 SaveChanges로 저장한다.
/// 권한 확인(관리자 여부)은 컨트롤러의 [AdminOnly]가 한다 — 이 서비스는 호출자가 관리자라고 가정한다.
/// </summary>
public interface IAdminService
{
    Task<List<SlaPolicyDto>> GetSlaPoliciesAsync(CancellationToken ct = default);
    Task<ServiceResult<SlaPolicyDto>> UpdateSlaPolicyAsync(int id, UpdateSlaPolicyRequest request, int actorId, CancellationToken ct = default);

    Task<List<AppSettingDto>> GetSettingsAsync(CancellationToken ct = default);
    Task<ServiceResult<AppSettingDto>> UpdateSettingAsync(string key, UpdateAppSettingRequest request, int actorId, CancellationToken ct = default);

    Task<List<AdminUserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<ServiceResult<AdminUserDto>> SetUserAdminAsync(int userId, bool isAdmin, int actorId, CancellationToken ct = default);

    Task<List<SettingChangeLogDto>> GetChangeLogsAsync(int take, CancellationToken ct = default);
}

public class AdminService : IAdminService
{
    // 입력 허용 범위. 1년(8760시간)을 넘는 SLA는 오타로 본다.
    private const int MaxHours = 8760;
    private const int MaxAutoCloseDays = 365;

    private readonly AppDbContext _db;

    public AdminService(AppDbContext db) => _db = db;

    // ---- SLA 정책 ----

    public async Task<List<SlaPolicyDto>> GetSlaPoliciesAsync(CancellationToken ct = default)
    {
        var policies = await _db.SlaPolicies.AsNoTracking().Include(p => p.Category).ToListAsync(ct);
        // 카테고리 표시 순서, 그 안에서 우선순위 열거형 순서(Normal→Urgent). Priority는 문자열로 저장돼 SQL 정렬은 알파벳순이 된다.
        return policies
            .OrderBy(p => p.Category.SortOrder).ThenBy(p => p.CategoryId)
            .ThenBy(p => p.Priority)
            .Select(SlaPolicyDto.From)
            .ToList();
    }

    public async Task<ServiceResult<SlaPolicyDto>> UpdateSlaPolicyAsync(int id, UpdateSlaPolicyRequest request, int actorId, CancellationToken ct = default)
    {
        if (request.FirstResponseHours is < 1 or > MaxHours)
            return ServiceResult<SlaPolicyDto>.Fail(Messages.SlaFirstResponseRange(MaxHours));
        if (request.ResolutionHours is < 1 or > MaxHours)
            return ServiceResult<SlaPolicyDto>.Fail(Messages.SlaResolutionRange(MaxHours));
        if (request.FirstResponseHours > request.ResolutionHours)
            return ServiceResult<SlaPolicyDto>.Fail(Messages.SlaFirstResponseOverResolution);
        if (request.AutoCloseDaysAfterResolved is < 1 or > MaxAutoCloseDays)
            return ServiceResult<SlaPolicyDto>.Fail(Messages.SlaAutoCloseRange(MaxAutoCloseDays));

        var policy = await _db.SlaPolicies.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy == null)
            return ServiceResult<SlaPolicyDto>.Fail(Messages.SlaPolicyNotFound, ServiceErrorType.NotFound);

        var now = DateTime.UtcNow;
        var target = $"{policy.Category.Name}/{policy.Priority}";

        void Change(string field, int oldValue, int newValue, Action apply)
        {
            if (oldValue == newValue) return;
            apply();
            Log(SettingChangeCategory.SlaPolicy, target, field, Str(oldValue), Str(newValue), actorId, now);
        }

        Change(nameof(SlaPolicy.FirstResponseHours), policy.FirstResponseHours, request.FirstResponseHours,
            () => policy.FirstResponseHours = request.FirstResponseHours);
        Change(nameof(SlaPolicy.ResolutionHours), policy.ResolutionHours, request.ResolutionHours,
            () => policy.ResolutionHours = request.ResolutionHours);
        Change(nameof(SlaPolicy.AutoCloseDaysAfterResolved), policy.AutoCloseDaysAfterResolved, request.AutoCloseDaysAfterResolved,
            () => policy.AutoCloseDaysAfterResolved = request.AutoCloseDaysAfterResolved);

        await _db.SaveChangesAsync(ct);
        return ServiceResult<SlaPolicyDto>.Success(SlaPolicyDto.From(policy));
    }

    // ---- 전역 설정 ----

    public async Task<List<AppSettingDto>> GetSettingsAsync(CancellationToken ct = default)
    {
        var stored = await _db.AppSettings.AsNoTracking()
            .Include(s => s.UpdatedBy)
            .ToDictionaryAsync(s => s.Key, ct);

        return AppSettingDefinitions.All
            .Select(d => ToDto(d, stored.GetValueOrDefault(d.Key)))
            .ToList();
    }

    public async Task<ServiceResult<AppSettingDto>> UpdateSettingAsync(string key, UpdateAppSettingRequest request, int actorId, CancellationToken ct = default)
    {
        var definition = AppSettingDefinitions.Find(key);
        if (definition == null)
            return ServiceResult<AppSettingDto>.Fail(Messages.SettingNotFound, ServiceErrorType.NotFound);
        if (request.Value < definition.Min || request.Value > definition.Max)
            return ServiceResult<AppSettingDto>.Fail(
                Messages.SettingOutOfRange(definition.Label.Current, definition.Min, definition.Max, definition.Unit.Current));

        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        var oldValue = setting?.Value ?? Str(definition.DefaultValue);
        var newValue = Str(request.Value);

        if (oldValue != newValue)
        {
            var now = DateTime.UtcNow;
            if (setting == null)
            {
                setting = new AppSetting { Key = key };
                _db.AppSettings.Add(setting);
            }
            setting.Value = newValue;
            setting.UpdatedAt = now;
            setting.UpdatedById = actorId;
            Log(SettingChangeCategory.AppSetting, key, "Value", oldValue, newValue, actorId, now);
            await _db.SaveChangesAsync(ct);
        }

        if (setting != null)
            await _db.Entry(setting).Reference(s => s.UpdatedBy).LoadAsync(ct);
        return ServiceResult<AppSettingDto>.Success(ToDto(definition, setting));
    }

    private static AppSettingDto ToDto(AppSettingDefinition d, AppSetting? stored) => new()
    {
        Key = d.Key,
        Label = d.Label.Current,
        Description = d.Description.Current,
        Unit = d.Unit.Current,
        Value = int.TryParse(stored?.Value, out var v) && v >= d.Min && v <= d.Max ? v : d.DefaultValue,
        DefaultValue = d.DefaultValue,
        Min = d.Min,
        Max = d.Max,
        UpdatedAt = stored?.UpdatedAt,
        UpdatedByName = stored?.UpdatedBy?.Name
    };

    // ---- 관리자 지정 ----

    public async Task<List<AdminUserDto>> GetUsersAsync(CancellationToken ct = default)
    {
        var users = await _db.Users.AsNoTracking()
            .OrderByDescending(u => u.IsAdmin)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);
        return users.Select(AdminUserDto.From).ToList();
    }

    public async Task<ServiceResult<AdminUserDto>> SetUserAdminAsync(int userId, bool isAdmin, int actorId, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null)
            return ServiceResult<AdminUserDto>.Fail(Messages.UserNotFound, ServiceErrorType.NotFound);

        if (user.IsAdmin == isAdmin)
            return ServiceResult<AdminUserDto>.Success(AdminUserDto.From(user)); // 멱등

        // 관리자가 0명이 되면 관리자 페이지에 아무도 들어올 수 없다(복구하려면 DB를 직접 고쳐야 함).
        if (!isAdmin && await _db.Users.CountAsync(u => u.IsAdmin, ct) <= 1)
            return ServiceResult<AdminUserDto>.Fail(Messages.LastAdminCannotBeRemoved, ServiceErrorType.Conflict);

        user.IsAdmin = isAdmin;
        Log(SettingChangeCategory.UserAdmin, user.Email, nameof(User.IsAdmin), Str(!isAdmin), Str(isAdmin), actorId, DateTime.UtcNow);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<AdminUserDto>.Success(AdminUserDto.From(user));
    }

    // ---- 변경 이력 ----

    public async Task<List<SettingChangeLogDto>> GetChangeLogsAsync(int take, CancellationToken ct = default)
    {
        return await _db.SettingChangeLogs.AsNoTracking()
            .OrderByDescending(l => l.ChangedAt)
            .ThenByDescending(l => l.Id)
            .Take(Math.Clamp(take, 1, 500))
            .Select(l => new SettingChangeLogDto
            {
                Id = l.Id,
                Category = l.Category,
                Target = l.Target,
                Field = l.Field,
                OldValue = l.OldValue,
                NewValue = l.NewValue,
                ChangedById = l.ChangedById,
                ChangedByName = l.ChangedBy.Name,
                ChangedAt = l.ChangedAt
            })
            .ToListAsync(ct);
    }

    private void Log(string category, string target, string field, string? oldValue, string? newValue, int actorId, DateTime now) =>
        _db.SettingChangeLogs.Add(new SettingChangeLog
        {
            Category = category,
            Target = target,
            Field = field,
            OldValue = oldValue,
            NewValue = newValue,
            ChangedById = actorId,
            ChangedAt = now
        });

    private static string Str(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Str(bool value) => value ? "true" : "false";
}
