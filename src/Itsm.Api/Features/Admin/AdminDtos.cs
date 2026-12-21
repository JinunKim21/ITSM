using Itsm.Api.Domain;

namespace Itsm.Api.Features.Admin;

// ---- SLA 정책 ----

public class SlaPolicyDto
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = null!;

    /// <summary>카테고리가 "사용 안 함"이어도 그 카테고리의 기존 티켓에는 계속 적용되므로 목록에 남긴다(화면에서 흐리게).</summary>
    public bool CategoryIsActive { get; set; }

    public TicketPriority Priority { get; set; }
    public int FirstResponseHours { get; set; }

    /// <summary>해결 목표 시간. 정지 시간을 뺀 경과 시간이 이를 넘으면 "SLA 초과"로 표시된다.</summary>
    public int ResolutionHours { get; set; }

    /// <summary>해결됨 이후 이 일수가 지나면 자동 종료.</summary>
    public int AutoCloseDaysAfterResolved { get; set; }

    /// <summary>p.Category가 로드된 상태여야 한다.</summary>
    public static SlaPolicyDto From(SlaPolicy p) => new()
    {
        Id = p.Id,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        CategoryIsActive = p.Category.IsActive,
        Priority = p.Priority,
        FirstResponseHours = p.FirstResponseHours,
        ResolutionHours = p.ResolutionHours,
        AutoCloseDaysAfterResolved = p.AutoCloseDaysAfterResolved
    };
}

public class UpdateSlaPolicyRequest
{
    public int FirstResponseHours { get; set; }
    public int ResolutionHours { get; set; }
    public int AutoCloseDaysAfterResolved { get; set; }
}

// ---- 전역 설정 ----

public class AppSettingDto
{
    public string Key { get; set; } = null!;
    public string Label { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string Unit { get; set; } = null!;
    public int Value { get; set; }
    public int DefaultValue { get; set; }
    public int Min { get; set; }
    public int Max { get; set; }

    /// <summary>관리자가 바꾼 적 없으면(기본값 사용 중) null.</summary>
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}

public class UpdateAppSettingRequest
{
    public int Value { get; set; }
}

// ---- 관리자 지정 ----

public class AdminUserDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = null!;
    public bool IsAdmin { get; set; }

    public static AdminUserDto From(User u) => new()
    {
        Id = u.Id,
        Name = u.Name,
        Email = u.Email,
        Department = u.Department,
        IsAdmin = u.IsAdmin
    };
}

public class SetUserAdminRequest
{
    public bool IsAdmin { get; set; }
}

// ---- 변경 이력 ----

public class SettingChangeLogDto
{
    public int Id { get; set; }
    public string Category { get; set; } = null!;
    public string Target { get; set; } = null!;
    public string Field { get; set; } = null!;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public int ChangedById { get; set; }
    public string ChangedByName { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
}
