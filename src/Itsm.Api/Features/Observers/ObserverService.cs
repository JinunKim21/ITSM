using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Observers;

/// <summary>참조자 추가/해제. 담당자인 사람은 참조자로 추가할 수 없다(409).</summary>
public interface IObserverService
{
    Task<ServiceResult<TicketDetailDto>> AddObserverAsync(int ticketId, AddObserverRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> RemoveObserverAsync(int ticketId, int userId, CancellationToken ct = default);
}

public class ObserverService : IObserverService
{
    private readonly AppDbContext _db;
    private readonly ITicketService _tickets;

    public ObserverService(AppDbContext db, ITicketService tickets)
    {
        _db = db;
        _tickets = tickets;
    }

    public async Task<ServiceResult<TicketDetailDto>> AddObserverAsync(int ticketId, AddObserverRequest request, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Assignees)
            .Include(t => t.Observers)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        var user = await _db.Users.FindAsync([request.UserId], ct);
        if (user == null)
            return ServiceResult<TicketDetailDto>.Fail($"UserId {request.UserId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        if (ticket.Assignees.Any(a => a.UserId == request.UserId))
            return ServiceResult<TicketDetailDto>.Fail(
                "이미 이 티켓의 담당자로 지정된 사용자는 참조자로 추가할 수 없습니다.", ServiceErrorType.Conflict);

        // 이미 참조자면 변경 없이 현재 상세를 돌려준다(멱등).
        if (!ticket.Observers.Any(o => o.UserId == request.UserId))
        {
            var now = DateTime.UtcNow;
            _db.TicketObservers.Add(new TicketObserver
            {
                TicketId = ticketId,
                UserId = request.UserId,
                AddedAt = now
            });
            ticket.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
        }

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<ServiceResult<TicketDetailDto>> RemoveObserverAsync(int ticketId, int userId, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.Include(t => t.Observers).FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        var target = ticket.Observers.FirstOrDefault(o => o.UserId == userId);
        if (target == null)
            return ServiceResult<TicketDetailDto>.Fail("해당 사용자는 이 티켓의 참조자가 아닙니다.", ServiceErrorType.NotFound);

        _db.TicketObservers.Remove(target);
        ticket.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }
}
