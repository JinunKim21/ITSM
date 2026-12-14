using Itsm.Api.Domain;

namespace Itsm.Api.Features.Comments;

/// <summary>
/// 내부 메모(TicketComment.IsInternal) = 그 티켓 담당자들끼리의 대화.
/// 그 티켓의 담당자만 보고 쓸 수 있다. 요청자·참조자·그 외 사용자에게는 보이지 않는다.
/// 담당자에서 빠지면 그때부터 안 보이고, 새로 지정되면 이전 내부 메모까지 모두 보인다(인수인계 용도).
/// 전역 역할이 없으므로(요청자/담당자는 티켓마다 정해짐) 판단 기준은 오직 "이 티켓의 담당자인가"다.
/// </summary>
public static class InternalNoteAccess
{
    public static bool CanView(IEnumerable<TicketAssignee> assignees, int? userId) =>
        userId != null && assignees.Any(a => a.UserId == userId);
}
