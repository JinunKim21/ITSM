namespace Itsm.Api.Domain;

/// <summary>
/// 관리자 페이지에서 바꾸는 전역 설정(key-value). 어떤 키가 있고 기본값·허용 범위가 무엇인지는
/// 코드(Features/Admin/AppSettingDefinitions)가 정하고, 이 테이블에는 관리자가 바꾼 값만 저장된다(행이 없으면 기본값).
/// 카테고리×우선순위별 SLA 값은 여기가 아니라 SlaPolicy 테이블에 있다.
/// </summary>
public class AppSetting
{
    public string Key { get; set; } = null!;
    public string Value { get; set; } = null!;

    public DateTime UpdatedAt { get; set; }
    public int UpdatedById { get; set; }
    public User UpdatedBy { get; set; } = null!;
}
