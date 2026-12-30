namespace Itsm.Api.Domain;

/// <summary>
/// 관리자 설정 변경 이력(감사 로그). 값 하나가 바뀔 때마다 한 행: 무엇을(Category+Target+Field), 무엇에서(OldValue)
/// 무엇으로(NewValue), 누가(ChangedBy), 언제(ChangedAt). SLA 정책·전역 설정·관리자 지정/해제가 모두 여기에 남는다.
/// 추가만 하고 수정·삭제하지 않는다.
/// </summary>
public class SettingChangeLog
{
    public int Id { get; set; }

    /// <summary>바뀐 대상의 종류. SettingChangeCategory 상수 중 하나.</summary>
    public string Category { get; set; } = null!;

    /// <summary>대상 식별자. SlaPolicy는 "{카테고리명}/Urgent"(2026-12-21 전 기록은 "Hardware/Urgent" 같은 유형), AppSetting은 설정 키, UserAdmin은 사용자 이메일.</summary>
    public string Target { get; set; } = null!;

    /// <summary>바뀐 필드. SlaPolicy는 "ResolutionHours" 등, AppSetting은 "Value", UserAdmin은 "IsAdmin".</summary>
    public string Field { get; set; } = null!;

    public string? OldValue { get; set; }
    public string? NewValue { get; set; }

    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
}

public static class SettingChangeCategory
{
    public const string SlaPolicy = "SlaPolicy";
    public const string AppSetting = "AppSetting";
    public const string UserAdmin = "UserAdmin";

    /// <summary>티켓 시스템 목록. Target=이름(순서 변경은 "*"), Field=Created/Name/IsActive/SortOrder.</summary>
    public const string TicketSystem = "TicketSystem";

    /// <summary>티켓 카테고리 목록. TicketSystem과 같은 형식.</summary>
    public const string TicketCategory = "TicketCategory";

    /// <summary>추가 휴일. Target=날짜(yyyy-MM-dd), Field="Name", 등록은 Old=null, 삭제는 New=null.</summary>
    public const string Holiday = "Holiday";
}
