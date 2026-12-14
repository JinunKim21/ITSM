using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Assignees;

/// <summary>담당자 지정/해제. 대표 담당자(IsPrimary) 교체·자동 승격, 참조자 자동 제거 포함.</summary>
public interface IAssigneeService
{
    Task<ServiceResult<TicketDetailDto>> AddAssigneeAsync(int ticketId, AddAssigneeRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> RemoveAssigneeAsync(int ticketId, int userId, CancellationToken ct = default);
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

    public async Task<ServiceResult<TicketDetailDto>> AddAssigneeAsync(int ticketId, AddAssigneeRequest request, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Assignees).FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        var user = await _db.Users.FindAsync([request.UserId], ct);
        if (user == null)
            return ServiceResult<TicketDetailDto>.Fail($"UserId {request.UserId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var existing = ticket.Assignees.FirstOrDefault(a => a.UserId == request.UserId);
        var now = DateTime.UtcNow;

        // "추가"는 대표를 빼앗지 않는다: 이미 대표인 사람을 IsPrimary=false로 다시 추가해도(게시판 일괄 지정) 대표 유지.
        // 담당자가 아무도 없던 티켓이면 첫 담당자가 대표가 된다(대표 없는 티켓이 생기지 않게).
        var makePrimary = request.IsPrimary || existing?.IsPrimary == true || ticket.Assignees.Count == 0;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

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

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<ServiceResult<TicketDetailDto>> RemoveAssigneeAsync(int ticketId, int userId, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Assignees).FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        var target = ticket.Assignees.FirstOrDefault(a => a.UserId == userId);
        if (target == null)
            return ServiceResult<TicketDetailDto>.Fail("해당 담당자가 이 티켓에 배정되어 있지 않습니다.", ServiceErrorType.NotFound);

        var wasPrimary = target.IsPrimary;

        // SaveChanges를 여러 번 나눠 하므로(대표 승격 시 유니크 인덱스 순서 때문) 트랜잭션으로 묶는다.
        // 마지막 저장에서 동시 수정 충돌(RowVersion)이 나도 담당자만 지워진 채 남지 않도록.
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        _db.TicketAssignees.Remove(target);
        await _db.SaveChangesAsync(ct);

        // 대표 담당자가 제거됐다면, 남은 담당자 중 가장 먼저 배정된 사람을 자동으로 대표 승격한다.
        // (목록 뷰 대표 아바타가 비지 않도록 하기 위한 임의 판단 — CLAUDE.md 결정 기록 참고)
        if (wasPrimary)
        {
            var promoted = ticket.Assignees
                .Where(a => a.UserId != userId)
                .OrderBy(a => a.AssignedAt)
                .FirstOrDefault();

            if (promoted != null)
            {
                promoted.IsPrimary = true;
                await _db.SaveChangesAsync(ct);
            }
        }

        ticket.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }
}
