using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;

namespace Itsm.Api.Features.StatusWorkflow;

/// <summary>
/// 상태 전이 + 핑퐁(SLA 정지 사유) 변경을 추적 중인 티켓 엔티티에 적용한다(저장은 호출자가 한다).
/// PATCH /status(StatusWorkflowService)와 상세 모달의 "저장"(PATCH /api/tickets/{id}, TicketService)이 같은 규칙을 쓰도록 분리했다.
/// 규칙 위반이면 아무것도 바꾸지 않고 에러 메시지를 돌려준다.
/// </summary>
public static class StatusChange
{
    /// <param name="targetStatus">목표 상태. null이거나 현재 상태와 같으면 전이하지 않는다.</param>
    /// <param name="reason">Reopened로 전이할 때 필수. 그 외엔 이벤트에 남기는 메모.</param>
    /// <param name="updatePingPongReason">false면 핑퐁 사유는 건드리지 않는다(null로 지우기와 구분).</param>
    /// <param name="changed">실제로 상태나 핑퐁 사유가 바뀌었는지.</param>
    /// <returns>규칙 위반 메시지. 성공이면 null.</returns>
    public static string? Apply(
        AppDbContext db,
        Ticket ticket,
        int actorUserId,
        TicketStatus? targetStatus,
        string? reason,
        bool updatePingPongReason,
        PingPongReason? pingPongReason,
        DateTime now,
        out bool changed)
    {
        changed = false;
        var fromStatus = ticket.Status;
        var toStatus = targetStatus ?? fromStatus;
        var isRealTransition = toStatus != fromStatus;

        // 먼저 전부 검사하고, 통과한 뒤에만 바꾼다 — 중간에 실패해서 일부만 바뀐 엔티티가 남지 않게.
        if (reason?.Length > InputLimits.StatusReason)
            return Messages.StatusReasonTooLong(InputLimits.StatusReason);
        // 정의에 없는 사유가 저장되면 화면에 표시할 수 없는 채로 SLA만 멈춘다.
        if (updatePingPongReason && pingPongReason is { } p && !Enum.IsDefined(p))
            return Messages.InvalidEnumValue(p.ToString(), nameof(PingPongReason));
        if (isRealTransition)
        {
            if (!StatusTransitions.IsAllowed(fromStatus, toStatus))
                return Messages.TransitionNotAllowed(fromStatus, toStatus);
            if (toStatus == TicketStatus.Reopened && string.IsNullOrWhiteSpace(reason))
                return Messages.ReopenReasonRequired;
        }

        // 핑퐁 사유는 전이 후 상태 기준으로 판단한다(InProgress로 들어가면서 동시에 사유를 걸 수 있음).
        // 전이로 InProgress를 벗어나면 기존 사유는 아래에서 자동 해제되므로, 같은 요청에서 다시 걸 수 없다.
        var pingPongAfterTransition = isRealTransition && toStatus != TicketStatus.InProgress ? null : ticket.PingPongReason;
        var pingPongChanges = updatePingPongReason && pingPongReason != pingPongAfterTransition;
        if (pingPongChanges && pingPongReason != null && toStatus != TicketStatus.InProgress)
            return Messages.PingPongOnlyInProgress;

        if (isRealTransition)
        {
            db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticket.Id,
                FromStatus = fromStatus,
                ToStatus = toStatus,
                ChangedById = actorUserId,
                Reason = reason,
                CreatedAt = now
            });

            if (toStatus == TicketStatus.Resolved)
                ticket.ResolvedAt = now;

            if (toStatus == TicketStatus.Closed)
                ticket.ClosedAt = now;

            if (toStatus == TicketStatus.Reopened)
            {
                // 재오픈되면 이전 Resolved/Closed 시각은 더 이상 유효하지 않다.
                ticket.ResolvedAt = null;
                ticket.ClosedAt = null;
            }

            // InProgress를 벗어나는 전이인데 핑퐁 정지 중이었다면, SLA 타이머를 자동으로 재개시킨다
            // (정지 사유가 남아있는 채로 다른 상태로 넘어가면 SLA 계산이 영원히 멈추기 때문).
            if (toStatus != TicketStatus.InProgress && ticket.PingPongReason != null)
            {
                db.TicketStatusEvents.Add(new TicketStatusEvent
                {
                    TicketId = ticket.Id,
                    FromStatus = toStatus,
                    ToStatus = toStatus,
                    PingPongReason = null,
                    IsSlaPauseEvent = true,
                    ChangedById = actorUserId,
                    Reason = "상태 전이로 인한 SLA 정지 자동 해제",
                    SystemReason = SystemReason.SlaPauseAutoReleased,
                    CreatedAt = now
                });
                ticket.PingPongReason = null;
            }

            ticket.Status = toStatus;
            changed = true;
        }

        // 핑퐁 사유 변경은 상태 전이와 별개 이벤트로 남긴다(CLAUDE.md "PingPongReason 변경 엔드포인트 위치" 참고).
        if (pingPongChanges)
        {
            db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticket.Id,
                FromStatus = ticket.Status,
                ToStatus = ticket.Status,
                PingPongReason = pingPongReason,
                IsSlaPauseEvent = true,
                ChangedById = actorUserId,
                Reason = reason,
                CreatedAt = now
            });
            ticket.PingPongReason = pingPongReason;
            changed = true;
        }

        return null;
    }
}
