using Itsm.Api.Domain;

namespace Itsm.Api.Shared;

/// <summary>enum 값의 한글 표시명. 목록 그룹 라벨 등에 사용(이후 내보내기에서도 공용으로 쓸 것).</summary>
public static class EnumLabels
{
    public static readonly IReadOnlyDictionary<TicketStatus, string> Status = new Dictionary<TicketStatus, string>
    {
        [TicketStatus.Received] = "접수됨",
        [TicketStatus.Triage] = "분류중",
        [TicketStatus.InProgress] = "처리중",
        [TicketStatus.Resolved] = "해결됨",
        [TicketStatus.Reopened] = "재오픈",
        [TicketStatus.Closed] = "종료됨",
    };

    public static readonly IReadOnlyDictionary<TicketPriority, string> Priority = new Dictionary<TicketPriority, string>
    {
        [TicketPriority.Normal] = "일반",
        [TicketPriority.Urgent] = "긴급",
    };

    public static readonly IReadOnlyDictionary<TicketType, string> Type = new Dictionary<TicketType, string>
    {
        [TicketType.Hardware] = "하드웨어",
        [TicketType.Account] = "계정",
        [TicketType.Software] = "소프트웨어",
        [TicketType.Network] = "네트워크",
    };
}
