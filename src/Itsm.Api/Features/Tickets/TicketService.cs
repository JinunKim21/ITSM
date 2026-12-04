using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Observers;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Tickets;

/// <summary>티켓 생성·수정·상세 조회. 상세 조회는 다른 기능(담당자/참조자/상태)도 변경 후 응답을 만들 때 쓴다.</summary>
public interface ITicketService
{
    Task<TicketDetailDto?> GetTicketDetailAsync(int ticketId, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(CreateTicketRequest request, CancellationToken ct = default);

    Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, UpdateTicketRequest request, CancellationToken ct = default);
}

public class TicketService : ITicketService
{
    private readonly AppDbContext _db;
    private readonly ISlaCalculator _sla;

    public TicketService(AppDbContext db, ISlaCalculator sla)
    {
        _db = db;
        _sla = sla;
    }

    public async Task<TicketDetailDto?> GetTicketDetailAsync(int ticketId, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .Include(t => t.Observers).ThenInclude(o => o.User)
            .Include(t => t.Comments).ThenInclude(c => c.Author)
            .Include(t => t.Comments).ThenInclude(c => c.Mentions)
            .Include(t => t.StatusEvents).ThenInclude(e => e.ChangedBy)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket == null) return null;

        var now = DateTime.UtcNow;
        var pausedDuration = await _sla.CalculatePausedDurationAsync(ticketId, now, ct);
        var slaPolicies = await _sla.GetPolicyLookupAsync(ct);

        return TicketDetailMapper.Map(ticket, pausedDuration, slaPolicies);
    }

    public async Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(CreateTicketRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<TicketDetailDto>.Fail("Title은 필수입니다.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return ServiceResult<TicketDetailDto>.Fail("Description은 필수입니다.");

        var requester = await _db.Users.FindAsync([request.RequesterId], ct);
        if (requester == null)
            return ServiceResult<TicketDetailDto>.Fail($"RequesterId {request.RequesterId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var actorId = request.CreatedByUserId ?? request.RequesterId;
        var actorExists = actorId == request.RequesterId || await _db.Users.AnyAsync(u => u.Id == actorId, ct);
        if (!actorExists)
            return ServiceResult<TicketDetailDto>.Fail($"CreatedByUserId {actorId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        // 참조자: 같은 userId가 여러 번 오면 한 번만 추가한다. 생성 시점엔 담당자가 없으므로
        // "담당자이면서 참조자" 충돌은 여기서 발생할 수 없다.
        var observerRequests = (request.Observers ?? new List<AddObserverRequest>())
            .DistinctBy(o => o.UserId)
            .ToList();
        if (observerRequests.Count > 0)
        {
            var observerIds = observerRequests.Select(o => o.UserId).ToList();
            var existingIds = await _db.Users.Where(u => observerIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
            var missing = observerIds.Except(existingIds).ToList();
            if (missing.Count > 0)
                return ServiceResult<TicketDetailDto>.Fail(
                    $"참조자 UserId {string.Join(", ", missing)}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);
        }

        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            TicketNumber = await GenerateTicketNumberAsync(ct),
            Title = request.Title.Trim(),
            Description = request.Description,
            RequesterId = request.RequesterId,
            Type = request.Type,
            Priority = request.Priority,
            Status = TicketStatus.Received,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var o in observerRequests)
            ticket.Observers.Add(new TicketObserver { UserId = o.UserId, AddedAt = now });

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(ct); // ticket.Id 확보 (FK로 필요)

        _db.TicketStatusEvents.Add(new TicketStatusEvent
        {
            TicketId = ticket.Id,
            FromStatus = null,
            ToStatus = TicketStatus.Received,
            ChangedById = actorId,
            CreatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        var detail = await GetTicketDetailAsync(ticket.Id, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, UpdateTicketRequest request, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        if (request.Title != null)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
                return ServiceResult<TicketDetailDto>.Fail("Title은 비워둘 수 없습니다.");
            ticket.Title = request.Title.Trim();
        }

        if (request.Description != null)
        {
            if (string.IsNullOrWhiteSpace(request.Description))
                return ServiceResult<TicketDetailDto>.Fail("Description은 비워둘 수 없습니다.");
            ticket.Description = request.Description;
        }

        if (request.Type is { } type) ticket.Type = type;
        if (request.Priority is { } priority) ticket.Priority = priority;

        if (request.DuplicateOfTicketId is { } dupId)
        {
            if (dupId == ticketId)
                return ServiceResult<TicketDetailDto>.Fail("자기 자신을 중복 원본으로 지정할 수 없습니다.");
            var dupExists = await _db.Tickets.AnyAsync(t => t.Id == dupId, ct);
            if (!dupExists)
                return ServiceResult<TicketDetailDto>.Fail($"DuplicateOfTicketId {dupId}에 해당하는 티켓이 없습니다.", ServiceErrorType.NotFound);
            ticket.DuplicateOfTicketId = dupId;
        }

        ticket.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var detail = await GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    /// <summary>"HD-" 뒤 숫자 중 최댓값 + 1. 동시 생성 경합 락은 없음(CLAUDE.md 결정 기록 참고).</summary>
    private async Task<string> GenerateTicketNumberAsync(CancellationToken ct)
    {
        var numbers = await _db.Tickets.Select(t => t.TicketNumber).ToListAsync(ct);
        var max = numbers
            .Select(n => n.Contains('-') ? n[(n.IndexOf('-') + 1)..] : n)
            .Select(s => int.TryParse(s, out var v) ? v : 0)
            .DefaultIfEmpty(1000)
            .Max();

        return $"HD-{Math.Max(max, 1000) + 1}";
    }
}
