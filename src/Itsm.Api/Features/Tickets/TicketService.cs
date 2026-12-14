using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Observers;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Auth;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Tickets;

/// <summary>티켓 생성·수정·상세 조회. 상세 조회는 다른 기능(담당자/참조자/상태)도 변경 후 응답을 만들 때 쓴다.</summary>
public interface ITicketService
{
    /// <summary>내부 메모는 현재 로그인 사용자가 이 티켓의 담당자일 때만 Timeline에 포함된다.</summary>
    Task<TicketDetailDto?> GetTicketDetailAsync(int ticketId, CancellationToken ct = default);

    /// <param name="createdByUserId">등록한 사람 = 현재 로그인 사용자. 컨트롤러가 넘긴다. 요청자(request.RequesterId)와 다를 수 있다.</param>
    Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(int createdByUserId, CreateTicketRequest request, CancellationToken ct = default);

    /// <param name="expectedVersion">클라이언트가 보고 있던 버전(If-Match). null이면 검사 안 함. 다르면 VersionConflictException(→ 409).</param>
    Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, UpdateTicketRequest request, byte[]? expectedVersion = null, CancellationToken ct = default);
}

public class TicketService : ITicketService
{
    private readonly AppDbContext _db;
    private readonly ISlaCalculator _sla;
    private readonly ICurrentUser _currentUser;

    public TicketService(AppDbContext db, ISlaCalculator sla, ICurrentUser currentUser)
    {
        _db = db;
        _sla = sla;
        _currentUser = currentUser;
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

        // 상세는 여러 기능(담당자·참조자·상태 변경)이 변경 후 응답으로도 돌려주므로,
        // 내부 메모를 볼 수 있는지는 호출자마다 넘기지 않고 여기서 현재 사용자로 판단한다.
        var viewer = await _currentUser.GetAsync(ct);
        return TicketDetailMapper.Map(ticket, pausedDuration, slaPolicies, viewer?.Id);
    }

    public async Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(int createdByUserId, CreateTicketRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<TicketDetailDto>.Fail("Title은 필수입니다.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return ServiceResult<TicketDetailDto>.Fail("Description은 필수입니다.");

        var requester = await _db.Users.FindAsync([request.RequesterId], ct);
        if (requester == null)
            return ServiceResult<TicketDetailDto>.Fail($"RequesterId {request.RequesterId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        // 담당자/참조자: 같은 userId가 여러 번 오면 한 번만 추가한다. 담당자로도 지정된 사람은
        // 참조자에서 뺀다 — "참조자를 담당자로 지정하면 참조자 행 자동 제거" 규칙과 같은 결과.
        var assigneeRequests = (request.Assignees ?? new List<AddAssigneeRequest>())
            .DistinctBy(a => a.UserId)
            .ToList();
        var assigneeIds = assigneeRequests.Select(a => a.UserId).ToHashSet();
        var observerRequests = (request.Observers ?? new List<AddObserverRequest>())
            .DistinctBy(o => o.UserId)
            .Where(o => !assigneeIds.Contains(o.UserId))
            .ToList();

        var memberIds = assigneeIds.Concat(observerRequests.Select(o => o.UserId)).ToList();
        if (memberIds.Count > 0)
        {
            var existingIds = await _db.Users.Where(u => memberIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
            var missing = memberIds.Except(existingIds).ToList();
            if (missing.Count > 0)
                return ServiceResult<TicketDetailDto>.Fail(
                    $"담당자/참조자 UserId {string.Join(", ", missing)}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);
        }

        // 대표 담당자는 정확히 한 명(IX_TicketAssignee_OnePrimaryPerTicket): IsPrimary로 표시된 첫 항목, 없으면 첫 항목.
        var primaryUserId = assigneeRequests.FirstOrDefault(a => a.IsPrimary)?.UserId
            ?? assigneeRequests.FirstOrDefault()?.UserId;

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

        foreach (var a in assigneeRequests)
            ticket.Assignees.Add(new TicketAssignee { UserId = a.UserId, AssignedAt = now, IsPrimary = a.UserId == primaryUserId });
        foreach (var o in observerRequests)
            ticket.Observers.Add(new TicketObserver { UserId = o.UserId, AddedAt = now });

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(ct); // ticket.Id 확보 (FK로 필요)

        _db.TicketStatusEvents.Add(new TicketStatusEvent
        {
            TicketId = ticket.Id,
            FromStatus = null,
            ToStatus = TicketStatus.Received,
            ChangedById = createdByUserId,
            CreatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        var detail = await GetTicketDetailAsync(ticket.Id, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, UpdateTicketRequest request, byte[]? expectedVersion = null, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        TicketVersion.EnsureMatches(ticket, expectedVersion);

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
