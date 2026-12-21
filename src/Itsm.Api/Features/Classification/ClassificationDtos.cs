using Itsm.Api.Domain;

namespace Itsm.Api.Features.Classification;

/// <summary>시스템 또는 카테고리 하나.</summary>
public class ClassificationItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int SortOrder { get; set; }

    /// <summary>false면 "사용 안 함" — 새 티켓·변경 때 고를 수 없지만 기존 티켓에는 그대로 보인다.</summary>
    public bool IsActive { get; set; }

    public static ClassificationItemDto From(ITicketClassification c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        SortOrder = c.SortOrder,
        IsActive = c.IsActive
    };
}

/// <summary>GET /api/classifications — 사용 안 함 항목까지 전부(기존 티켓 표시·필터용), 표시 순서대로.</summary>
public class ClassificationsDto
{
    public List<ClassificationItemDto> Systems { get; set; } = new();
    public List<ClassificationItemDto> Categories { get; set; } = new();
}

/// <summary>관리자: 추가(POST)·수정(PUT). 추가할 때 IsActive는 무시(항상 사용).</summary>
public class SaveClassificationRequest
{
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; } = true;
}

/// <summary>관리자: 순서 바꾸기. 그 목록의 모든 id를 원하는 순서대로.</summary>
public class ReorderClassificationRequest
{
    public List<int> Ids { get; set; } = new();
}

public enum ClassificationKind
{
    System,
    Category
}
