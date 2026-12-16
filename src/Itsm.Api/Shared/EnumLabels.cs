using Itsm.Api.Domain;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Shared;

/// <summary>
/// enum 값의 표시명(한국어·영어). 목록 그룹 라벨(요청 언어 → .Current)·알림 메일(받는 사람 언어 → .For(locale))에 사용.
/// 프론트 shared/i18n/locales(ko.ts/en.ts)의 enums 문구와 같게 맞출 것.
/// </summary>
public static class EnumLabels
{
    public static readonly IReadOnlyDictionary<TicketStatus, LocalizedText> Status = new Dictionary<TicketStatus, LocalizedText>
    {
        [TicketStatus.Received] = new("접수됨", "Received"),
        [TicketStatus.Triage] = new("확인중", "Triage"),
        [TicketStatus.InProgress] = new("처리중", "In progress"),
        [TicketStatus.Resolved] = new("해결됨", "Resolved"),
        [TicketStatus.Reopened] = new("재오픈", "Reopened"),
        [TicketStatus.Closed] = new("종료", "Closed"),
    };

    public static readonly IReadOnlyDictionary<TicketPriority, LocalizedText> Priority = new Dictionary<TicketPriority, LocalizedText>
    {
        [TicketPriority.Normal] = new("보통", "Normal"),
        [TicketPriority.Urgent] = new("긴급", "Urgent"),
    };

    public static readonly IReadOnlyDictionary<TicketType, LocalizedText> Type = new Dictionary<TicketType, LocalizedText>
    {
        [TicketType.Hardware] = new("하드웨어", "Hardware"),
        [TicketType.Account] = new("계정·권한", "Account & access"),
        [TicketType.Software] = new("소프트웨어", "Software"),
        [TicketType.Network] = new("네트워크", "Network"),
    };
}
