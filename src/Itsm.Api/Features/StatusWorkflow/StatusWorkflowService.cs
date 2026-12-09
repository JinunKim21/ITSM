using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.StatusWorkflow;

/// <summary>상태 전이 + 핑퐁(SLA 정지 사유) 설정/해제.</summary>
public interface IStatusWorkflowService
{
    /// <param name="actorUserId">변경한 사람 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    /// <param name="expectedVersion">클라이언트가 보고 있던 버전(If-Match). null이면 검사 안 함. 다르면 VersionConflictException(→ 409).</param>
    Task<ServiceResult<TicketDetailDto>> UpdateStatusAsync(int ticketId, int actorUserId, UpdateTicketStatusRequest request, byte[]? expectedVersion = null, CancellationToken ct = default);
}

public class StatusWorkflowService : IStatusWorkflowService
{
    private readonly AppDbContext _db;
    private readonly ITicketService _tickets;

    public StatusWorkflowService(AppDbContext db, ITicketService tickets)
    {
        _db = db;
        _tickets = tickets;
    }

    public async Task<ServiceResult<TicketDetailDto>> UpdateStatusAsync(int ticketId, int actorUserId, UpdateTicketStatusRequest request, byte[]? expectedVersion = null, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        // 전이 규칙 검사보다 먼저: 오래된 화면에서 보낸 요청은 "전이 불가"(400)가 아니라 충돌(409)로 안내한다.
        TicketVersion.EnsureMatches(ticket, expectedVersion);

        var now = DateTime.UtcNow;
        var fromStatus = ticket.Status;
        var isRealTransition = request.Status != fromStatus;

        if (isRealTransition)
        {
            if (!StatusTransitions.IsAllowed(fromStatus, request.Status))
                return ServiceResult<TicketDetailDto>.Fail($"{fromStatus} -> {request.Status} 전이는 허용되지 않습니다.");

            if (request.Status == TicketStatus.Reopened && string.IsNullOrWhiteSpace(request.Reason))
                return ServiceResult<TicketDetailDto>.Fail("Reopened로 전이하려면 Reason이 필수입니다.");

            _db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticketId,
                FromStatus = fromStatus,
                ToStatus = request.Status,
                ChangedById = actorUserId,
                Reason = request.Reason,
                CreatedAt = now
            });

            if (request.Status == TicketStatus.Resolved)
                ticket.ResolvedAt = now;

            if (request.Status == TicketStatus.Closed)
                ticket.ClosedAt = now;

            if (request.Status == TicketStatus.Reopened)
            {
                // 재오픈되면 이전 Resolved/Closed 시각은 더 이상 유효하지 않다.
                ticket.ResolvedAt = null;
                ticket.ClosedAt = null;
            }

            // InProgress를 벗어나는 전이인데 핑퐁 정지 중이었다면, SLA 타이머를 자동으로 재개시킨다
            // (정지 사유가 남아있는 채로 다른 상태로 넘어가면 SLA 계산이 영원히 멈추기 때문).
            if (request.Status != TicketStatus.InProgress && ticket.PingPongReason != null)
            {
                _db.TicketStatusEvents.Add(new TicketStatusEvent
                {
                    TicketId = ticketId,
                    FromStatus = request.Status,
                    ToStatus = request.Status,
                    PingPongReason = null,
                    IsSlaPauseEvent = true,
                    ChangedById = actorUserId,
                    Reason = "상태 전이로 인한 SLA 정지 자동 해제",
                    CreatedAt = now
                });
                ticket.PingPongReason = null;
            }

            ticket.Status = request.Status;
        }

        // PingPongReason 변경 처리. 상태 전이(위)와는 별개 이벤트로 기록한다 — 설계 판단은
        // CLAUDE.md "결정 기록" 참고: PATCH /status 한 엔드포인트에 얹되, 이벤트는 분리해서 남긴다.
        if (request.UpdatePingPongReason)
        {
            var newReason = request.PingPongReason;
            if (newReason != ticket.PingPongReason)
            {
                if (newReason != null && ticket.Status != TicketStatus.InProgress)
                    return ServiceResult<TicketDetailDto>.Fail("PingPongReason은 InProgress 상태에서만 설정할 수 있습니다.");

                _db.TicketStatusEvents.Add(new TicketStatusEvent
                {
                    TicketId = ticketId,
                    FromStatus = ticket.Status,
                    ToStatus = ticket.Status,
                    PingPongReason = newReason,
                    IsSlaPauseEvent = true,
                    ChangedById = actorUserId,
                    Reason = request.Reason,
                    CreatedAt = now
                });
                ticket.PingPongReason = newReason;
            }
        }

        if (!isRealTransition && !request.UpdatePingPongReason)
            return ServiceResult<TicketDetailDto>.Fail("변경할 내용이 없습니다 (Status가 동일하고 PingPongReason 변경 요청도 없습니다).");

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }
}
