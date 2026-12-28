using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.StatusWorkflow;

/// <summary>
/// 상태 전이 + 핑퐁(SLA 정지 사유) 설정/해제 — PATCH /api/tickets/{id}/status.
/// 상세 모달은 "저장" 한 번에 담당자·참조자와 함께 PATCH /api/tickets/{id}로 바꾸고, 이 API는 게시판 일괄 상태 변경이 쓴다.
/// 규칙 자체는 StatusChange에 있어 두 경로가 같다.
/// </summary>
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
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);

        // 전이 규칙 검사보다 먼저: 오래된 화면에서 보낸 요청은 "전이 불가"(400)가 아니라 충돌(409)로 안내한다.
        TicketVersion.EnsureMatches(ticket, expectedVersion);

        // 종료된 티켓은 읽기 전용. 다른 상태로의 전이도 원래 불가능하다.
        if (ticket.Status == TicketStatus.Closed)
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketClosed);

        if (request.Status == ticket.Status && !request.UpdatePingPongReason)
            return ServiceResult<TicketDetailDto>.Fail(Messages.NothingToChange);

        var now = DateTime.UtcNow;
        var statusBefore = ticket.Status;
        var error = StatusChange.Apply(_db, ticket, actorUserId, request.Status, request.Reason,
            request.UpdatePingPongReason, request.PingPongReason, now, out _);
        if (error != null)
            return ServiceResult<TicketDetailDto>.Fail(error);

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        // 저장된 뒤에는 요청이 취소돼도 끝까지 간다(알림 메일이 빠지지 않게).
        var detail = await _tickets.GetTicketDetailAsync(ticketId, CancellationToken.None);
        return ServiceResult<TicketDetailDto>.Success(detail!,
            new TicketChanges([], ticket.Status != statusBefore ? ticket.Status : null, request.Reason));
    }
}
