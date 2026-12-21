using System.Globalization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Classification;

/// <summary>
/// 티켓 분류(시스템·카테고리) 목록 조회와 관리자 편집(추가·이름 변경·사용 안 함·순서).
/// 지우지 않는다 — 티켓이 참조하므로 "사용 안 함"으로 숨긴다. 변경은 관리자 변경 이력(SettingChangeLog)에 남는다.
/// 카테고리를 추가하면 SLA 정책(카테고리 × 우선순위) 2행이 기본값으로 같은 SaveChanges에 만들어진다.
/// 권한 확인(관리자 여부)은 컨트롤러의 [AdminOnly]가 한다.
/// </summary>
public interface IClassificationService
{
    Task<ClassificationsDto> GetAllAsync(CancellationToken ct = default);

    Task<ServiceResult<ClassificationItemDto>> CreateAsync(ClassificationKind kind, SaveClassificationRequest request, int actorId, CancellationToken ct = default);
    Task<ServiceResult<ClassificationItemDto>> UpdateAsync(ClassificationKind kind, int id, SaveClassificationRequest request, int actorId, CancellationToken ct = default);
    Task<ServiceResult<List<ClassificationItemDto>>> ReorderAsync(ClassificationKind kind, List<int> ids, int actorId, CancellationToken ct = default);
}

public class ClassificationService : IClassificationService
{
    public const int MaxNameLength = 100;

    private readonly AppDbContext _db;

    public ClassificationService(AppDbContext db) => _db = db;

    public async Task<ClassificationsDto> GetAllAsync(CancellationToken ct = default) => new()
    {
        Systems = (await _db.TicketSystems.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(ct))
            .Select(ClassificationItemDto.From).ToList(),
        Categories = (await _db.TicketCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync(ct))
            .Select(ClassificationItemDto.From).ToList()
    };

    public Task<ServiceResult<ClassificationItemDto>> CreateAsync(ClassificationKind kind, SaveClassificationRequest request, int actorId, CancellationToken ct = default) =>
        kind == ClassificationKind.System
            ? CreateAsync(_db.TicketSystems, SettingChangeCategory.TicketSystem, request, actorId, null, ct)
            : CreateAsync(_db.TicketCategories, SettingChangeCategory.TicketCategory, request, actorId, AddDefaultSlaPolicies, ct);

    public Task<ServiceResult<ClassificationItemDto>> UpdateAsync(ClassificationKind kind, int id, SaveClassificationRequest request, int actorId, CancellationToken ct = default) =>
        kind == ClassificationKind.System
            ? UpdateAsync(_db.TicketSystems, SettingChangeCategory.TicketSystem, id, request, actorId, ct)
            : UpdateAsync(_db.TicketCategories, SettingChangeCategory.TicketCategory, id, request, actorId, ct);

    public Task<ServiceResult<List<ClassificationItemDto>>> ReorderAsync(ClassificationKind kind, List<int> ids, int actorId, CancellationToken ct = default) =>
        kind == ClassificationKind.System
            ? ReorderAsync(_db.TicketSystems, SettingChangeCategory.TicketSystem, ids, actorId, ct)
            : ReorderAsync(_db.TicketCategories, SettingChangeCategory.TicketCategory, ids, actorId, ct);

    // ---- 공통 구현 (시스템·카테고리 모두) ----

    private async Task<ServiceResult<ClassificationItemDto>> CreateAsync<T>(
        DbSet<T> set, string logCategory, SaveClassificationRequest request, int actorId,
        Action<T>? onCreated, CancellationToken ct)
        where T : class, ITicketClassification, new()
    {
        var name = request.Name?.Trim() ?? "";
        if (ValidateName(name) is { } error)
            return ServiceResult<ClassificationItemDto>.Fail(error);

        var all = await set.ToListAsync(ct);
        if (all.Any(c => SameName(c.Name, name)))
            return ServiceResult<ClassificationItemDto>.Fail(Messages.ClassificationNameDuplicate(name), ServiceErrorType.Conflict);

        var item = new T
        {
            Name = name,
            SortOrder = all.Count == 0 ? 1 : all.Max(c => c.SortOrder) + 1,
            IsActive = true
        };
        set.Add(item);
        onCreated?.Invoke(item);
        Log(logCategory, name, "Created", null, name, actorId, DateTime.UtcNow);

        await _db.SaveChangesAsync(ct);
        return ServiceResult<ClassificationItemDto>.Success(ClassificationItemDto.From(item));
    }

    private async Task<ServiceResult<ClassificationItemDto>> UpdateAsync<T>(
        DbSet<T> set, string logCategory, int id, SaveClassificationRequest request, int actorId, CancellationToken ct)
        where T : class, ITicketClassification
    {
        var name = request.Name?.Trim() ?? "";
        if (ValidateName(name) is { } error)
            return ServiceResult<ClassificationItemDto>.Fail(error);

        var all = await set.ToListAsync(ct);
        var item = all.FirstOrDefault(c => c.Id == id);
        if (item == null)
            return ServiceResult<ClassificationItemDto>.Fail(Messages.ClassificationNotFound, ServiceErrorType.NotFound);

        if (all.Any(c => c.Id != id && SameName(c.Name, name)))
            return ServiceResult<ClassificationItemDto>.Fail(Messages.ClassificationNameDuplicate(name), ServiceErrorType.Conflict);

        // 사용 중인 항목이 하나도 없으면 새 티켓을 만들 수 없다.
        if (item.IsActive && !request.IsActive && all.Count(c => c.IsActive) <= 1)
            return ServiceResult<ClassificationItemDto>.Fail(Messages.LastActiveClassification, ServiceErrorType.Conflict);

        var now = DateTime.UtcNow;
        var oldName = item.Name;
        if (oldName != name)
        {
            item.Name = name;
            Log(logCategory, name, nameof(ITicketClassification.Name), oldName, name, actorId, now);
        }
        if (item.IsActive != request.IsActive)
        {
            Log(logCategory, name, nameof(ITicketClassification.IsActive), Str(item.IsActive), Str(request.IsActive), actorId, now);
            item.IsActive = request.IsActive;
        }

        await _db.SaveChangesAsync(ct);
        return ServiceResult<ClassificationItemDto>.Success(ClassificationItemDto.From(item));
    }

    private async Task<ServiceResult<List<ClassificationItemDto>>> ReorderAsync<T>(
        DbSet<T> set, string logCategory, List<int> ids, int actorId, CancellationToken ct)
        where T : class, ITicketClassification
    {
        var all = await set.ToListAsync(ct);
        // 빠진 항목·없는 항목·중복이 있으면 순서가 모호해진다 — 전체 목록을 정확히 한 번씩 받는다.
        if (ids.Count != all.Count || ids.Distinct().Count() != ids.Count || !all.All(c => ids.Contains(c.Id)))
            return ServiceResult<List<ClassificationItemDto>>.Fail(Messages.ClassificationOrderInvalid);

        var before = all.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).Select(c => c.Name).ToList();
        var byId = all.ToDictionary(c => c.Id);
        for (var i = 0; i < ids.Count; i++)
            byId[ids[i]].SortOrder = i + 1;
        var after = ids.Select(id => byId[id].Name).ToList();

        if (!before.SequenceEqual(after))
            Log(logCategory, "*", nameof(ITicketClassification.SortOrder), Join(before), Join(after), actorId, DateTime.UtcNow);

        await _db.SaveChangesAsync(ct);
        return ServiceResult<List<ClassificationItemDto>>.Success(
            ids.Select(id => ClassificationItemDto.From(byId[id])).ToList());
    }

    /// <summary>새 카테고리의 SLA 정책(보통·긴급)을 기본값으로 같이 만든다. 관리자가 SLA 정책 탭에서 고친다.</summary>
    private void AddDefaultSlaPolicies(TicketCategory category)
    {
        foreach (var priority in Enum.GetValues<TicketPriority>())
        {
            var policy = SlaPolicy.Default(priority);
            policy.Category = category;
            _db.SlaPolicies.Add(policy);
        }
    }

    private static string? ValidateName(string name)
    {
        if (name.Length == 0) return Messages.ClassificationNameRequired;
        if (name.Length > MaxNameLength) return Messages.ClassificationNameTooLong(MaxNameLength);
        return null;
    }

    // DB 유니크 인덱스(기본 정렬 규칙: 대소문자 무시)와 같은 기준으로 미리 검사해 409로 안내한다.
    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);

    private static string Join(IEnumerable<string> names)
    {
        var s = string.Join(", ", names);
        return s.Length <= 1000 ? s : s[..999] + "…";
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

    private static string Str(bool value) => value.ToString(CultureInfo.InvariantCulture).ToLowerInvariant();
}
