namespace Itsm.Api.Domain;

/// <summary>
/// 관리자가 목록을 관리하는 티켓 분류(시스템·카테고리)의 공통 모양.
/// 티켓이 참조하므로 지우지 않고 IsActive=false(사용 안 함)로 숨긴다 — 새 티켓·변경 때 고를 수 없고, 기존 티켓에는 그대로 보인다.
/// 이름은 번역하지 않는다(시스템명은 고유명사, 카테고리는 영어 그대로 쓰기로 함).
/// </summary>
public interface ITicketClassification
{
    int Id { get; }
    string Name { get; set; }

    /// <summary>선택 목록·게시판 그룹의 표시 순서(작을수록 앞).</summary>
    int SortOrder { get; set; }

    bool IsActive { get; set; }
}

/// <summary>티켓이 어느 업무 시스템에 대한 요청인지(VTS/VKS, SAP, MES, 기타 …). 2026-12-21 유형(TicketType)을 대체.</summary>
public class TicketSystem : ITicketClassification
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// 요청의 성격(Data/Query, Bug/Error …). 모든 시스템에 공통인 목록.
/// SLA 정책은 카테고리 × 우선순위로 정해진다 — 카테고리를 추가하면 SLA 정책 2행(보통·긴급)이 기본값으로 같이 만들어진다.
/// </summary>
public class TicketCategory : ITicketClassification
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
