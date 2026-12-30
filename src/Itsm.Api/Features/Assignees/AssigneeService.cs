using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Assignees;

/// <summary>
/// 담당자 한 명 추가(게시판 일괄 지정용). 대표 지정, 참조자 자동 제거 포함.
/// 상세 모달의 담당자 변경(해제 포함)은 TicketService.UpdateTicketAsync → AssigneeSync가 맡는다.
/// </summary>
public interface IAssigneeService
{
    /// <param name="actorUserId">지정한 사람 = 현재 로그인 사용자(변경 이력의 행위자). 컨트롤러가 넘긴다.</param>
    Task<ServiceResult<TicketDetailDto>> AddAssigneeAsync(int ticketId, int actorUserId, AddAssigneeRequest request, CancellationToken ct = default);
}

public class AssigneeService : IAssigneeService
{
    private readonly AppDbContext _db;
    private readonly ITicketService _tickets;

    public AssigneeService(AppDbContext db, ITicketService tickets)
    {
        _db = db;
        _tickets = tickets;
    }

    public async Task<ServiceResult<TicketDetailDto>> AddAssigneeAsync(int ticketId, int actorUserId, AddAssigneeRequest request, CancellationToken ct = default)
    {
        var saved = await DbRetry.InTransactionAsync(_db,
            token => SaveAssigneeAsync(ticketId, actorUserId, request, token),
            async r => r.Value is { } t && await _db.Tickets.AnyAsync(x => x.Id == t.Id && x.RowVersion == t.RowVersion),
            ct);
        if (!saved.Succeeded)
            return ServiceResult<TicketDetailDto>.Fail(saved.Error!, saved.ErrorType);

        // 저장된 뒤에는 요청이 취소돼도 끝까지 간다(알림 메일이 빠지지 않게).
        var detail = await _tickets.GetTicketDetailAsync(ticketId, CancellationToken.None);
        return ServiceResult<TicketDetailDto>.Success(detail!, saved.Changes);
    }

    /// <summary>검사 + 저장. DbRetry가 트랜잭션 안에서 부르며, 순간 끊김이면 처음부터 다시 불린다.</summary>
    private async Task<ServiceResult<Ticket>> SaveAssigneeAsync(int ticketId, int actorUserId, AddAssigneeRequest request, CancellationToken ct)
    {
        var ticket = await _db.Tickets.Include(t => t.Assignees).FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<Ticket>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);

        if (ticket.Status == TicketStatus.Closed)
            return ServiceResult<Ticket>.Fail(Messages.TicketClosed);

        var user = await _db.Users.FindAsync([request.UserId], ct);
        if (user == null)
            return ServiceResult<Ticket>.Fail(Messages.UserIdNotFound(request.UserId), ServiceErrorType.NotFound);

        var existing = ticket.Assignees.FirstOrDefault(a => a.UserId == request.UserId);
        var now = DateTime.UtcNow;
        var fieldsBefore = FieldChangeRecorder.Capture(ticket);

        // "추가"는 대표를 빼앗지 않는다: 이미 대표인 사람을 IsPrimary=false로 다시 추가해도(게시판 일괄 지정) 대표 유지.
        // 담당자가 아무도 없던 티켓이면 첫 담당자가 대표가 된다(대표 없는 티켓이 생기지 않게).
        var makePrimary = request.IsPrimary || existing?.IsPrimary == true || ticket.Assignees.Count == 0;

        // 참조자였던 사람을 담당자로 지정하면 참조자 행은 제거한다
        // (한 사람이 같은 티켓의 담당자이면서 참조자일 수 없음 — CLAUDE.md 결정 기록 참고).
        var formerObserver = await _db.TicketObservers
            .FirstOrDefaultAsync(o => o.TicketId == ticketId && o.UserId == request.UserId, ct);
        if (formerObserver != null)
            _db.TicketObservers.Remove(formerObserver);

        if (makePrimary)
        {
            // IX_TicketAssignee_OnePrimaryPerTicket(티켓당 IsPrimary=1은 최대 1행) 위반을 피하려면
            // 기존 대표 담당자를 먼저 내리고 저장한 뒤에 신규/기존 행을 대표로 올려야 한다
            // (CLAUDE.md "TicketAssignee 대표 담당자 유일성" 결정 기록 참고).
            var demoted = ticket.Assignees.Where(a => a.IsPrimary && a.UserId != request.UserId).ToList();
            if (demoted.Count > 0)
            {
                foreach (var other in demoted)
                    other.IsPrimary = false;
                await _db.SaveChangesAsync(ct);
            }
        }

        if (existing != null)
        {
            existing.IsPrimary = makePrimary;
        }
        else
        {
            _db.TicketAssignees.Add(new TicketAssignee
            {
                TicketId = ticketId,
                UserId = request.UserId,
                IsPrimary = makePrimary,
                AssignedAt = now
            });
        }

        await FieldChangeRecorder.RecordAsync(_db, ticket, fieldsBefore, actorUserId, now, ct);
        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        // 이미 담당자였던 사람은 알리지 않는다.
        return ServiceResult<Ticket>.Success(ticket,
            existing == null ? new TicketChanges([request.UserId]) : null);
    }
}
