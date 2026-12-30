using System.Globalization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Admin;

public class HolidayDto
{
    /// <summary>관리자가 등록한 휴일의 id. 기본 공휴일은 null(삭제할 수 없음).</summary>
    public int? Id { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = null!;
}

public class AddHolidayRequest
{
    public DateOnly Date { get; set; }
    public string? Name { get; set; }
}

/// <summary>
/// 휴일 목록(코드가 계산하는 한국 공휴일 + 관리자가 추가한 휴일)과 추가·삭제.
/// 저장하면 SLA 초과 표시와 자동 종료에 바로 반영된다(매번 다시 계산하므로 진행 중인 티켓에도).
/// </summary>
public interface IHolidayService
{
    Task<ServiceResult<List<HolidayDto>>> GetAsync(int year, CancellationToken ct = default);
    Task<ServiceResult<HolidayDto>> AddAsync(AddHolidayRequest request, int actorId, CancellationToken ct = default);
    Task<ServiceResult<HolidayDto>> DeleteAsync(int id, int actorId, CancellationToken ct = default);
}

public class HolidayService : IHolidayService
{
    private const int MaxNameLength = 100;

    private readonly AppDbContext _db;

    public HolidayService(AppDbContext db) => _db = db;

    public async Task<ServiceResult<List<HolidayDto>>> GetAsync(int year, CancellationToken ct = default)
    {
        if (!IsSupportedYear(year)) return ServiceResult<List<HolidayDto>>.Fail(YearRangeMessage);

        var from = new DateOnly(year, 1, 1);
        var to = new DateOnly(year, 12, 31);
        var extra = await _db.Holidays.AsNoTracking().Where(h => h.Date >= from && h.Date <= to).ToListAsync(ct);

        return ServiceResult<List<HolidayDto>>.Success(
            KoreanHolidays.ForYear(year).Select(h => new HolidayDto { Date = h.Key, Name = h.Value.Current })
                .Concat(extra.Select(ToDto))
                .OrderBy(h => h.Date)
                .ToList());
    }

    public async Task<ServiceResult<HolidayDto>> AddAsync(AddHolidayRequest request, int actorId, CancellationToken ct = default)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            return ServiceResult<HolidayDto>.Fail(Messages.ClassificationNameRequired);
        if (name.Length > MaxNameLength)
            return ServiceResult<HolidayDto>.Fail(Messages.ClassificationNameTooLong(MaxNameLength));
        if (!IsSupportedYear(request.Date.Year))
            return ServiceResult<HolidayDto>.Fail(YearRangeMessage);
        if (KoreanHolidays.ForYear(request.Date.Year).TryGetValue(request.Date, out var builtIn))
            return ServiceResult<HolidayDto>.Fail(Messages.HolidayDuplicate(builtIn.Current), ServiceErrorType.Conflict);
        if (KoreanHolidays.IsWeekend(request.Date))
            return ServiceResult<HolidayDto>.Fail(Messages.HolidayOnWeekend);

        var existing = await _db.Holidays.AsNoTracking().FirstOrDefaultAsync(h => h.Date == request.Date, ct);
        if (existing != null)
            return ServiceResult<HolidayDto>.Fail(Messages.HolidayDuplicate(existing.Name), ServiceErrorType.Conflict);

        var now = DateTime.UtcNow;
        var holiday = new Holiday { Date = request.Date, Name = name, CreatedAt = now, CreatedById = actorId };
        _db.Holidays.Add(holiday);
        Log(holiday.Date, null, name, actorId, now);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<HolidayDto>.Success(ToDto(holiday));
    }

    public async Task<ServiceResult<HolidayDto>> DeleteAsync(int id, int actorId, CancellationToken ct = default)
    {
        var holiday = await _db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holiday == null)
            return ServiceResult<HolidayDto>.Fail(Messages.HolidayNotFound, ServiceErrorType.NotFound);

        _db.Holidays.Remove(holiday);
        Log(holiday.Date, holiday.Name, null, actorId, DateTime.UtcNow);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<HolidayDto>.Success(ToDto(holiday));
    }

    private static bool IsSupportedYear(int year) => year is >= KoreanHolidays.MinYear and <= KoreanHolidays.MaxYear;

    private static string YearRangeMessage => Messages.HolidayYearRange(KoreanHolidays.MinYear, KoreanHolidays.MaxYear);

    private static HolidayDto ToDto(Holiday h) => new() { Id = h.Id, Date = h.Date, Name = h.Name };

    private void Log(DateOnly date, string? oldName, string? newName, int actorId, DateTime now) =>
        _db.SettingChangeLogs.Add(new SettingChangeLog
        {
            Category = SettingChangeCategory.Holiday,
            Target = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Field = nameof(Holiday.Name),
            OldValue = oldName,
            NewValue = newName,
            ChangedById = actorId,
            ChangedAt = now
        });
}
