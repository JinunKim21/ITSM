using Itsm.Api.Domain;

namespace Itsm.Api.Features.StatusWorkflow;

/// <summary>
/// 상태 전이 규칙 (CLAUDE.md / docs/scaffold-request.md 섹션 4와 동일하게 유지할 것).
/// 허용되지 않는 FromStatus -> ToStatus 요청은 400.
/// </summary>
public static class StatusTransitions
{
    public static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> Allowed = new Dictionary<TicketStatus, TicketStatus[]>
    {
        [TicketStatus.Received] = [TicketStatus.Triage, TicketStatus.InProgress],
        [TicketStatus.Triage] = [TicketStatus.InProgress],
        [TicketStatus.InProgress] = [TicketStatus.Resolved],
        [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.Reopened],
        [TicketStatus.Reopened] = [TicketStatus.InProgress],
        [TicketStatus.Closed] = [],
    };

    public static bool IsAllowed(TicketStatus from, TicketStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
}
