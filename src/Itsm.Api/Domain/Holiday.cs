namespace Itsm.Api.Domain;

/// <summary>
/// 관리자가 추가로 등록한 휴일(임시공휴일, 선거일, 회사 휴무일). SLA와 자동 종료가 이 날을 세지 않는다.
/// 한국 법정 공휴일과 대체공휴일은 여기에 넣지 않는다 — 코드(Features/Sla/KoreanHolidays)가 계산한다.
/// </summary>
public class Holiday
{
    public int Id { get; set; }

    /// <summary>한국 날짜 기준. 날짜마다 하나(유니크).</summary>
    public DateOnly Date { get; set; }
    public string Name { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;
}
