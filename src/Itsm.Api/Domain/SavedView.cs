namespace Itsm.Api.Domain;

/// <summary>
/// 사용자가 저장한 티켓 목록 필터/그룹/정렬 프리셋 ("저장된 뷰" 탭).
/// 필터 조합 자체는 자주 바뀔 수 있는 프론트엔드 관심사라 스키마화하지 않고,
/// 쿼리스트링 그대로(JSON 문자열)를 저장해서 재적용한다 — 최소 스키마 원칙.
/// </summary>
public class SavedView
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public int OwnerUserId { get; set; }
    public User Owner { get; set; } = null!;

    /// <summary>TicketListQuery를 JSON 직렬화한 문자열. 서버는 파싱하지 않고 그대로 저장/반환만 한다.</summary>
    public string FiltersJson { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
