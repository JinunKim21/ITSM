using System.Text.Json.Serialization;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;

namespace Itsm.Api.Features.Board;

/// <summary>게시판 목록 행 하나. 대표 담당자(IsPrimary)만 아바타로 노출하고 나머지는 개수만.</summary>
public class TicketListItemDto
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = null!;
    public string Title { get; set; } = null!;
    public int SystemId { get; set; }
    public string SystemName { get; set; } = null!;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = null!;

    /// <summary>Group by 시스템/카테고리의 그룹 순서(관리자가 정한 표시 순서). 응답에는 싣지 않는다.</summary>
    [JsonIgnore] public int SystemSortOrder { get; set; }
    [JsonIgnore] public int CategorySortOrder { get; set; }

    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public PingPongReason? PingPongReason { get; set; }

    public int RequesterId { get; set; }
    public string RequesterName { get; set; } = null!;

    public AssigneeDto? PrimaryAssignee { get; set; }
    public int AssigneeCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    /// <summary>PingPongReason != null 여부를 그대로 노출 (SLA 타이머 정지 표시용).</summary>
    public bool IsSlaPaused { get; set; }

    /// <summary>
    /// SlaPolicy(카테고리+우선순위) 기준 해결 목표 시간 대비, 정지 시간을 제외한 경과 시간이 초과했는지.
    /// 정책이 없으면 항상 false.
    /// </summary>
    public bool IsOverdue { get; set; }
}

public class TicketGroupDto
{
    public string Key { get; set; } = null!;
    public string Label { get; set; } = null!;
    public int Count { get; set; }
    public List<TicketListItemDto> Items { get; set; } = new();
}

public class TicketListResponse
{
    public List<TicketGroupDto> Groups { get; set; } = new();
    public int TotalCount { get; set; }
}
