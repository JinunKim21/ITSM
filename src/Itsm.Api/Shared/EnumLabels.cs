using Itsm.Api.Domain;

namespace Itsm.Api.Shared;

/// <summary>enum 값의 한글 표시명. 목록 그룹 라벨·알림 메일 등에 사용. 프론트 shared/lib/enumMeta.ts와 같은 문구로 맞출 것.</summary>
public static class EnumLabels
{
    public static readonly IReadOnlyDictionary<TicketStatus, string> Status = new Dictionary<TicketStatus, string>
    {
        [TicketStatus.Received] = "접수됨",
        [TicketStatus.Triage] = "확인중",
        [TicketStatus.InProgress] = "처리중",
        [TicketStatus.Resolved] = "해결됨",
        [TicketStatus.Reopened] = "재오픈",
        [TicketStatus.Closed] = "종료",
    };

    public static readonly IReadOnlyDictionary<TicketPriority, string> Priority = new Dictionary<TicketPriority, string>
    {
        [TicketPriority.Normal] = "보통",
        [TicketPriority.Urgent] = "긴급",
    };

    public static readonly IReadOnlyDictionary<TicketType, string> Type = new Dictionary<TicketType, string>
    {
        [TicketType.Hardware] = "하드웨어",
        [TicketType.Account] = "계정·권한",
        [TicketType.Software] = "소프트웨어",
        [TicketType.Network] = "네트워크",
    };
}
