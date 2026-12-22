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

    public static readonly IReadOnlyDictionary<PingPongReason, LocalizedText> PingPong = new Dictionary<PingPongReason, LocalizedText>
    {
        [PingPongReason.UserReply] = new("사용자 답변 대기", "Waiting for user reply"),
        [PingPongReason.VendorCheck] = new("협력사/타팀 확인 대기", "Waiting on vendor / other team"),
        [PingPongReason.ConditionChange] = new("조건·상황 변경 확인중", "Checking changed conditions"),
        [PingPongReason.Question] = new("추가 질문 발생", "Follow-up question"),
    };
}
