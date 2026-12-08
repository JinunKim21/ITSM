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
/// (프론트의 TicketListQuery 직렬화 형태를 그대로 신뢰). 소유자는 바디로 받지 않고 현재 로그인 사용자로 정한다.
/// </summary>
public class CreateSavedViewRequest
{
    public string Name { get; set; } = null!;
    public string FiltersJson { get; set; } = null!;
}
