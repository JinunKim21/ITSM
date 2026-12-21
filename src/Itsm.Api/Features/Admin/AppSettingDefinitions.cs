using Itsm.Api.Data;
using Itsm.Api.Shared.Localization;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Admin;

/// <summary>
/// 관리자 페이지에서 바꿀 수 있는 전역 설정 하나의 정의(키·표시 이름·기본값·허용 범위).
/// 이름·설명·단위는 화면에 그대로 나가므로 한국어·영어를 함께 적는다(요청 언어에 맞는 쪽이 응답에 실림).
/// </summary>
public sealed record AppSettingDefinition(
    string Key,
    LocalizedText Label,
    LocalizedText Description,
    LocalizedText Unit,
    int DefaultValue,
    int Min,
    int Max);

/// <summary>
/// 전역 설정 목록. 새 설정을 추가하려면 여기에 정의를 하나 더하고, 쓰는 쪽에서 IAppSettings.GetIntAsync(키)로 읽으면 된다
/// (DB 마이그레이션 필요 없음 — AppSetting 테이블에는 관리자가 바꾼 값만 저장되고, 행이 없으면 DefaultValue).
/// 카테고리×우선순위마다 다른 SLA 값(해결 목표 시간, 자동 종료 일수 등)은 여기가 아니라 SlaPolicy 테이블에 둔다.
/// 지금은 정수 설정만 있다. 다른 형식이 필요해지면 정의에 형식을 추가할 것(저장 컬럼은 이미 문자열).
/// </summary>
public static class AppSettingDefinitions
{
    public const string AutoCloseIntervalMinutes = "AutoClose.IntervalMinutes";
    public const string AttachmentMaxFileSizeMb = "Attachments.MaxFileSizeMB";

    public static readonly IReadOnlyList<AppSettingDefinition> All =
    [
        new(AutoCloseIntervalMinutes,
            new("자동 종료 확인 주기", "Auto-close check interval"),
            new("해결됨 티켓 중 자동 종료 기한이 지난 것을 몇 분마다 찾아 종료할지. 바꾼 값은 다음 확인부터 적용됩니다.",
                "How often (in minutes) to find resolved tickets past their auto-close date and close them. A new value takes effect from the next check."),
            new("분", "min"), DefaultValue: 60, Min: 5, Max: 1440),
        new(AttachmentMaxFileSizeMb,
            new("첨부파일 최대 크기", "Maximum attachment size"),
            new("티켓에 올릴 수 있는 파일 하나의 최대 크기. 이미 올라간 파일에는 영향이 없습니다.",
                "The largest single file that can be attached to a ticket. Files already uploaded are not affected."),
            new("MB", "MB"), DefaultValue: 20, Min: 1, Max: 100),
    ];

    public static AppSettingDefinition? Find(string key) =>
        All.FirstOrDefault(d => string.Equals(d.Key, key, StringComparison.Ordinal));
}

/// <summary>전역 설정 값 읽기. 관리자가 바꾼 값이 없거나 형식/범위가 맞지 않으면 기본값.</summary>
public interface IAppSettings
{
    Task<int> GetIntAsync(string key, CancellationToken ct = default);
}

public class AppSettings : IAppSettings
{
    private readonly AppDbContext _db;

    public AppSettings(AppDbContext db) => _db = db;

    public async Task<int> GetIntAsync(string key, CancellationToken ct = default)
    {
        var definition = AppSettingDefinitions.Find(key)
            ?? throw new ArgumentException($"정의되지 않은 설정 키입니다: {key}", nameof(key));

        var stored = await _db.AppSettings.AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);

        return int.TryParse(stored, out var value) && value >= definition.Min && value <= definition.Max
            ? value
            : definition.DefaultValue;
    }
}
