namespace Itsm.Api.Features.SavedViews;

public class SavedViewDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int OwnerUserId { get; set; }
    public string FiltersJson { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// POST /api/saved-views 요청 본문. FiltersJson은 서버가 파싱/검증하지 않고 그대로 저장한다
/// (프론트의 TicketListQuery 직렬화 형태를 그대로 신뢰) — TODO: 인증 붙으면 OwnerUserId는
/// 요청 바디가 아니라 인증 컨텍스트에서 가져와야 한다.
/// </summary>
public class CreateSavedViewRequest
{
    public string Name { get; set; } = null!;
    public int OwnerUserId { get; set; }
    public string FiltersJson { get; set; } = null!;
}
