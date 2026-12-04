using Itsm.Api.Contracts;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Services;

public class TicketService : ITicketService
{
    private readonly AppDbContext _db;

    public TicketService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// 상태 전이 규칙 (CLAUDE.md / docs/scaffold-request.md 섹션 4와 동일하게 유지할 것).
    /// 허용되지 않는 FromStatus -> ToStatus 요청은 400.
    /// </summary>
    internal static readonly Dictionary<TicketStatus, TicketStatus[]> AllowedTransitions = new()
    {
        [TicketStatus.Received] = [TicketStatus.Triage, TicketStatus.InProgress],
        [TicketStatus.Triage] = [TicketStatus.InProgress],
        [TicketStatus.InProgress] = [TicketStatus.Resolved],
        [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.Reopened],
        [TicketStatus.Reopened] = [TicketStatus.InProgress],
        [TicketStatus.Closed] = [],
    };

    private static readonly Dictionary<TicketStatus, string> StatusLabels = new()
    {
        [TicketStatus.Received] = "접수됨",
        [TicketStatus.Triage] = "분류중",
        [TicketStatus.InProgress] = "처리중",
        [TicketStatus.Resolved] = "해결됨",
        [TicketStatus.Reopened] = "재오픈",
        [TicketStatus.Closed] = "종료됨",
    };

    private static readonly Dictionary<TicketPriority, string> PriorityLabels = new()
    {
        [TicketPriority.Normal] = "일반",
        [TicketPriority.Urgent] = "긴급",
    };

    private static readonly Dictionary<TicketType, string> TypeLabels = new()
    {
        [TicketType.Hardware] = "하드웨어",
        [TicketType.Account] = "계정",
        [TicketType.Software] = "소프트웨어",
        [TicketType.Network] = "네트워크",
    };

    // =====================================================================
    // 목록 조회
    // =====================================================================

    public async Task<TicketListResponse> GetTicketListAsync(TicketListQuery query, CancellationToken ct = default)
    {
        var ticketsQuery = _db.Tickets
            .Include(t => t.Requester)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .AsQueryable();

        if (query.Status is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Status.Contains(t.Status));
        if (query.Priority is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Priority.Contains(t.Priority));
        if (query.Type is { Count: > 0 })
            ticketsQuery = ticketsQuery.Where(t => query.Type.Contains(t.Type));
        if (query.AssigneeId is int assigneeId)
            ticketsQuery = ticketsQuery.Where(t => t.Assignees.Any(a => a.UserId == assigneeId));
        if (query.ObserverId is int observerId)
            ticketsQuery = ticketsQuery.Where(t => t.Observers.Any(o => o.UserId == observerId));
        if (query.PingPongOnly == true)
            ticketsQuery = ticketsQuery.Where(t => t.PingPongReason != null);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            ticketsQuery = ticketsQuery.Where(t => t.Title.Contains(search) || t.TicketNumber.Contains(search));
        }

        var tickets = await ticketsQuery.ToListAsync(ct);

        // 이 시스템 규모(상담원 ~100명, 티켓 수 적음)에서는 정지시간/SLA 계산을 매번 인메모리로
        // 해도 성능 문제가 되지 않는다 (CLAUDE.md 참고). DB에 컬럼 캐싱하지 않는다.
        var now = DateTime.UtcNow;
        var pausedByTicket = await GetPausedDurationsAsync(tickets.Select(t => t.Id).ToList(), now, ct);
        var slaPolicies = await GetSlaPolicyLookupAsync(ct);

        var items = tickets
            .Select(t => MapToListItem(t, pausedByTicket.GetValueOrDefault(t.Id), slaPolicies))
            .ToList();

        if (string.Equals(query.SlaState, "overdue", StringComparison.OrdinalIgnoreCase))
            items = items.Where(i => i.IsOverdue).ToList();

        items = SortItems(items, query.SortBy, query.SortDir);

        var totalCount = items.Count;

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize < 1 ? 50 : Math.Min(query.PageSize, 500);

        // 참고(설계 판단): 페이징은 그룹핑 이전의 "필터+정렬된 전체 목록"에 적용하고,
        // 그룹핑은 그 페이지 안에서만 이뤄진다. 그룹별로 전체를 다 보여주는 무한 그룹 UI가
        // 아니라, 게시판형 페이지 단위 목록이 기본 요구사항이기 때문. (CLAUDE.md 결정 기록 참고)
        var paged = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        var groups = GroupItems(paged, query.GroupBy);

        return new TicketListResponse { Groups = groups, TotalCount = totalCount };
    }

    // =====================================================================
    // 상세 조회
    // =====================================================================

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
        var pausedDuration = await CalculatePausedDurationAsync(ticketId, now, ct);
        var slaPolicies = await GetSlaPolicyLookupAsync(ct);

        return MapToDetail(ticket, pausedDuration, slaPolicies);
    }

    private static TicketDetailDto MapToDetail(Ticket ticket, TimeSpan pausedDuration, Dictionary<(TicketType, TicketPriority), SlaPolicy> slaPolicies)
    {
        // 댓글(TicketComment)과 상태변경 로그(TicketStatusEvent)는 DB에서는 분리된 테이블이지만,
        // 상세 화면 타임라인에서만 시간순으로 병합한다 (설계 원칙, CLAUDE.md 참고).
        var timeline = new List<TicketTimelineEntryDto>();

        timeline.AddRange(ticket.Comments.Select(c => new TicketTimelineEntryDto
        {
            Kind = "Comment",
            CreatedAt = c.CreatedAt,
            CommentId = c.Id,
            AuthorId = c.AuthorId,
            AuthorName = c.Author.Name,
            Body = c.Body,
            IsInternal = c.IsInternal,
            MentionedUserIds = c.Mentions.Select(m => m.MentionedUserId).ToList()
        }));

        timeline.AddRange(ticket.StatusEvents.Select(e => new TicketTimelineEntryDto
        {
            Kind = "StatusChange",
            CreatedAt = e.CreatedAt,
            StatusEventId = e.Id,
            FromStatus = e.FromStatus,
            ToStatus = e.ToStatus,
            PingPongReason = e.PingPongReason,
            IsSlaPauseEvent = e.IsSlaPauseEvent,
            ChangedById = e.ChangedById,
            ChangedByName = e.ChangedBy.Name,
            Reason = e.Reason
        }));

        timeline = timeline.OrderBy(e => e.CreatedAt).ToList();

        return new TicketDetailDto
        {
            Id = ticket.Id,
            TicketNumber = ticket.TicketNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            RequesterId = ticket.RequesterId,
            RequesterName = ticket.Requester.Name,
            Type = ticket.Type,
            Priority = ticket.Priority,
            Status = ticket.Status,
            PingPongReason = ticket.PingPongReason,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            DuplicateOfTicketId = ticket.DuplicateOfTicketId,
            Assignees = ticket.Assignees
                .OrderByDescending(a => a.IsPrimary)
                .ThenBy(a => a.AssignedAt)
                .Select(MapAssignee)
                .ToList(),
            Observers = ticket.Observers
                .OrderBy(o => o.Role)
                .ThenBy(o => o.AddedAt)
                .Select(MapObserver)
                .ToList(),
            IsSlaPaused = ticket.PingPongReason != null,
            IsOverdue = ComputeIsOverdue(ticket, pausedDuration, slaPolicies),
            PausedDurationMinutes = pausedDuration.TotalMinutes,
            Timeline = timeline
        };
    }

    // =====================================================================
    // 생성 / 수정
    // =====================================================================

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

        // 참조자: 같은 userId가 여러 번 오면 마지막 Role을 쓴다. 생성 시점엔 담당자가 없으므로
        // "담당자이면서 참조자" 충돌은 여기서 발생할 수 없다.
        var observerRequests = (request.Observers ?? new List<AddObserverRequest>())
            .GroupBy(o => o.UserId)
            .Select(g => g.Last())
            .ToList();
        if (observerRequests.FirstOrDefault(o => !Enum.IsDefined(o.Role)) is { } badRole)
            return ServiceResult<TicketDetailDto>.Fail($"'{badRole.Role}'은(는) 유효한 참조 역할이 아닙니다.");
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
            ticket.Observers.Add(new TicketObserver { UserId = o.UserId, Role = o.Role, AddedAt = now });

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

    // =====================================================================
    // 상태 전이 / 핑퐁(SLA 정지) 처리
    // =====================================================================

    public async Task<ServiceResult<TicketDetailDto>> UpdateStatusAsync(int ticketId, UpdateTicketStatusRequest request, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        var actor = await _db.Users.FindAsync([request.ActorUserId], ct);
        if (actor == null)
            return ServiceResult<TicketDetailDto>.Fail($"ActorUserId {request.ActorUserId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var now = DateTime.UtcNow;
        var fromStatus = ticket.Status;
        var isRealTransition = request.Status != fromStatus;

        if (isRealTransition)
        {
            if (!AllowedTransitions.TryGetValue(fromStatus, out var allowed) || !allowed.Contains(request.Status))
                return ServiceResult<TicketDetailDto>.Fail($"{fromStatus} -> {request.Status} 전이는 허용되지 않습니다.");

            if (request.Status == TicketStatus.Reopened && string.IsNullOrWhiteSpace(request.Reason))
                return ServiceResult<TicketDetailDto>.Fail("Reopened로 전이하려면 Reason이 필수입니다.");

            _db.TicketStatusEvents.Add(new TicketStatusEvent
            {
                TicketId = ticketId,
                FromStatus = fromStatus,
                ToStatus = request.Status,
                ChangedById = request.ActorUserId,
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
                    ChangedById = request.ActorUserId,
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
                    ChangedById = request.ActorUserId,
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

        var detail = await GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    // =====================================================================
    // 담당자
    // =====================================================================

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

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // 참조자(CC/Supervisor)였던 사람을 담당자로 지정하면 참조자 행은 제거한다
        // (한 사람이 같은 티켓의 담당자이면서 참조자일 수 없음 — CLAUDE.md 결정 기록 참고).
        var formerObserver = await _db.TicketObservers
            .FirstOrDefaultAsync(o => o.TicketId == ticketId && o.UserId == request.UserId, ct);
        if (formerObserver != null)
            _db.TicketObservers.Remove(formerObserver);

        if (request.IsPrimary)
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
            existing.IsPrimary = request.IsPrimary;
        }
        else
        {
            _db.TicketAssignees.Add(new TicketAssignee
            {
                TicketId = ticketId,
                UserId = request.UserId,
                IsPrimary = request.IsPrimary,
                AssignedAt = now
            });
        }

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var detail = await GetTicketDetailAsync(ticketId, ct);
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

        var detail = await GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    // =====================================================================
    // 참조자 (CC / Supervisor)
    // =====================================================================

    public async Task<ServiceResult<TicketDetailDto>> AddObserverAsync(int ticketId, AddObserverRequest request, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Assignees)
            .Include(t => t.Observers)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<TicketDetailDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        if (!Enum.IsDefined(request.Role))
            return ServiceResult<TicketDetailDto>.Fail($"'{request.Role}'은(는) 유효한 참조 역할이 아닙니다.");

        var user = await _db.Users.FindAsync([request.UserId], ct);
        if (user == null)
            return ServiceResult<TicketDetailDto>.Fail($"UserId {request.UserId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        if (ticket.Assignees.Any(a => a.UserId == request.UserId))
            return ServiceResult<TicketDetailDto>.Fail(
                "이미 이 티켓의 담당자로 지정된 사용자는 참조자로 추가할 수 없습니다.", ServiceErrorType.Conflict);

        var now = DateTime.UtcNow;
        var existing = ticket.Observers.FirstOrDefault(o => o.UserId == request.UserId);
        if (existing != null)
        {
            existing.Role = request.Role;
        }
        else
        {
            _db.TicketObservers.Add(new TicketObserver
            {
                TicketId = ticketId,
                UserId = request.UserId,
                Role = request.Role,
                AddedAt = now
            });
        }

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var detail = await GetTicketDetailAsync(ticketId, ct);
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

        var detail = await GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    // =====================================================================
    // 댓글
    // =====================================================================

    public async Task<List<CommentDto>> GetCommentsAsync(int ticketId, CancellationToken ct = default)
    {
        var comments = await _db.TicketComments
            .Where(c => c.TicketId == ticketId)
            .Include(c => c.Author)
            .Include(c => c.Mentions)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        return comments.Select(c => MapComment(c)).ToList();
    }

    public async Task<ServiceResult<CommentDto>> AddCommentAsync(int ticketId, CreateCommentRequest request, CancellationToken ct = default)
    {
        var ticketExists = await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct);
        if (!ticketExists)
            return ServiceResult<CommentDto>.Fail("티켓을 찾을 수 없습니다.", ServiceErrorType.NotFound);

        if (string.IsNullOrWhiteSpace(request.Body))
            return ServiceResult<CommentDto>.Fail("Body는 비워둘 수 없습니다.");

        var author = await _db.Users.FindAsync([request.AuthorId], ct);
        if (author == null)
            return ServiceResult<CommentDto>.Fail($"AuthorId {request.AuthorId}에 해당하는 사용자가 없습니다.", ServiceErrorType.NotFound);

        var mentionIds = request.MentionedUserIds?.Distinct().ToList() ?? [];
        if (mentionIds.Count > 0)
        {
            var validCount = await _db.Users.CountAsync(u => mentionIds.Contains(u.Id), ct);
            if (validCount != mentionIds.Count)
                return ServiceResult<CommentDto>.Fail("MentionedUserIds에 존재하지 않는 사용자가 포함되어 있습니다.");
        }

        var comment = new TicketComment
        {
            TicketId = ticketId,
            AuthorId = request.AuthorId,
            Body = request.Body,
            IsInternal = request.IsInternal,
            CreatedAt = DateTime.UtcNow
        };
        _db.TicketComments.Add(comment);
        await _db.SaveChangesAsync(ct);

        foreach (var mentionedUserId in mentionIds)
            _db.CommentMentions.Add(new CommentMention { CommentId = comment.Id, MentionedUserId = mentionedUserId });

        if (mentionIds.Count > 0)
            await _db.SaveChangesAsync(ct);

        // TODO(Teams 연동은 범위 밖): @멘션 대상에게 Teams 알림을 보내는 훅은 여기 추가될 예정.

        return ServiceResult<CommentDto>.Success(new CommentDto
        {
            Id = comment.Id,
            TicketId = comment.TicketId,
            AuthorId = comment.AuthorId,
            AuthorName = author.Name,
            Body = comment.Body,
            IsInternal = comment.IsInternal,
            CreatedAt = comment.CreatedAt,
            MentionedUserIds = mentionIds
        });
    }

    private static CommentDto MapComment(TicketComment c) => new()
    {
        Id = c.Id,
        TicketId = c.TicketId,
        AuthorId = c.AuthorId,
        AuthorName = c.Author.Name,
        Body = c.Body,
        IsInternal = c.IsInternal,
        CreatedAt = c.CreatedAt,
        MentionedUserIds = c.Mentions.Select(m => m.MentionedUserId).ToList()
    };

    // =====================================================================
    // SLA 정지 시간 계산 (이벤트 소싱 — 컬럼 캐싱 없음, CLAUDE.md 참고)
    // =====================================================================

    public async Task<TimeSpan> CalculatePausedDurationAsync(int ticketId, DateTime? asOf = null, CancellationToken ct = default)
    {
        var events = await _db.TicketStatusEvents
            .Where(e => e.TicketId == ticketId && e.IsSlaPauseEvent)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

        return PairPauseEvents(events, asOf ?? DateTime.UtcNow);
    }

    private async Task<Dictionary<int, TimeSpan>> GetPausedDurationsAsync(List<int> ticketIds, DateTime asOf, CancellationToken ct)
    {
        if (ticketIds.Count == 0) return new Dictionary<int, TimeSpan>();

        var events = await _db.TicketStatusEvents
            .Where(e => ticketIds.Contains(e.TicketId) && e.IsSlaPauseEvent)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

        return events
            .GroupBy(e => e.TicketId)
            .ToDictionary(g => g.Key, g => PairPauseEvents(g, asOf));
    }

    /// <summary>
    /// IsSlaPauseEvent=true 이벤트들을 시간순으로 페어링한다.
    /// PingPongReason != null인 이벤트 = 정지 시작, PingPongReason == null인 이벤트 = 재개.
    /// 마지막 정지가 아직 재개되지 않았다면 asOf까지를 정지 시간으로 계산한다.
    /// </summary>
    private static TimeSpan PairPauseEvents(IEnumerable<TicketStatusEvent> pauseEventsAnyOrder, DateTime asOf)
    {
        var total = TimeSpan.Zero;
        DateTime? pauseStart = null;

        foreach (var e in pauseEventsAnyOrder.OrderBy(e => e.CreatedAt))
        {
            if (e.PingPongReason != null)
            {
                pauseStart ??= e.CreatedAt; // 이미 정지 중이면 중복 시작 이벤트는 무시(데이터 이상 방어)
            }
            else if (pauseStart != null)
            {
                total += e.CreatedAt - pauseStart.Value;
                pauseStart = null;
            }
        }

        if (pauseStart != null && asOf > pauseStart.Value)
            total += asOf - pauseStart.Value;

        return total;
    }

    // =====================================================================
    // 매핑 / 헬퍼
    // =====================================================================

    private static TicketListItemDto MapToListItem(Ticket t, TimeSpan pausedDuration, Dictionary<(TicketType, TicketPriority), SlaPolicy> slaPolicies)
    {
        var primary = t.Assignees.FirstOrDefault(a => a.IsPrimary);

        return new TicketListItemDto
        {
            Id = t.Id,
            TicketNumber = t.TicketNumber,
            Title = t.Title,
            Type = t.Type,
            Priority = t.Priority,
            Status = t.Status,
            PingPongReason = t.PingPongReason,
            RequesterId = t.RequesterId,
            RequesterName = t.Requester.Name,
            PrimaryAssignee = primary == null ? null : MapAssignee(primary),
            AssigneeCount = t.Assignees.Count,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            ResolvedAt = t.ResolvedAt,
            IsSlaPaused = t.PingPongReason != null,
            IsOverdue = ComputeIsOverdue(t, pausedDuration, slaPolicies)
        };
    }

    private static AssigneeDto MapAssignee(TicketAssignee a) => new()
    {
        UserId = a.UserId,
        Name = a.User.Name,
        Department = a.User.Department,
        IsPrimary = a.IsPrimary,
        AssignedAt = a.AssignedAt
    };

    private static ObserverDto MapObserver(TicketObserver o) => new()
    {
        UserId = o.UserId,
        Name = o.User.Name,
        Department = o.User.Department,
        Role = o.Role,
        AddedAt = o.AddedAt
    };

    /// <summary>
    /// SlaPolicy(Type+Priority) 기준 해결 목표 시간 대비, 정지 시간을 제외한 경과 시간이 초과했는지.
    /// - Closed 티켓은 더 이상 SLA 초과 여부를 추적하지 않는다(항상 false).
    /// - Resolved 티켓은 ResolvedAt까지의 경과 시간으로 "제때 해결했는지"를 판단한다.
    /// - 그 외(진행 중/재오픈) 티켓은 지금(now)까지의 경과 시간으로 판단한다.
    /// 해당 Type+Priority 조합에 정책이 없으면 판단 불가로 보고 false.
    /// </summary>
    private static bool ComputeIsOverdue(Ticket t, TimeSpan pausedDuration, Dictionary<(TicketType, TicketPriority), SlaPolicy> slaPolicies)
    {
        if (t.Status == TicketStatus.Closed) return false;
        if (!slaPolicies.TryGetValue((t.Type, t.Priority), out var policy)) return false;

        var endTime = t.Status == TicketStatus.Resolved ? (t.ResolvedAt ?? DateTime.UtcNow) : DateTime.UtcNow;
        var elapsed = endTime - t.CreatedAt - pausedDuration;

        return elapsed > TimeSpan.FromHours(policy.ResolutionHours);
    }

    private static List<TicketListItemDto> SortItems(List<TicketListItemDto> items, string sortBy, string sortDir)
    {
        var desc = !string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        IOrderedEnumerable<TicketListItemDto> ordered = sortBy?.ToLowerInvariant() switch
        {
            "createdat" => desc ? items.OrderByDescending(i => i.CreatedAt) : items.OrderBy(i => i.CreatedAt),
            "priority" => desc ? items.OrderByDescending(i => i.Priority) : items.OrderBy(i => i.Priority),
            "status" => desc ? items.OrderByDescending(i => i.Status) : items.OrderBy(i => i.Status),
            "ticketnumber" => desc ? items.OrderByDescending(i => i.TicketNumber) : items.OrderBy(i => i.TicketNumber),
            _ => desc ? items.OrderByDescending(i => i.UpdatedAt) : items.OrderBy(i => i.UpdatedAt),
        };

        return ordered.ToList();
    }

    private static List<TicketGroupDto> GroupItems(List<TicketListItemDto> items, string groupBy)
    {
        switch (groupBy?.ToLowerInvariant())
        {
            case "status":
                return items.GroupBy(i => i.Status)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = StatusLabels[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "priority":
                return items.GroupBy(i => i.Priority)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = PriorityLabels[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "type":
                return items.GroupBy(i => i.Type)
                    .Select(g => new TicketGroupDto { Key = g.Key.ToString(), Label = TypeLabels[g.Key], Count = g.Count(), Items = g.ToList() })
                    .ToList();

            case "assignee":
                return items.GroupBy(i => i.PrimaryAssignee?.UserId ?? 0)
                    .Select(g => new TicketGroupDto
                    {
                        Key = g.Key == 0 ? "unassigned" : g.Key.ToString(),
                        Label = g.Key == 0 ? "미배정" : g.First().PrimaryAssignee!.Name,
                        Count = g.Count(),
                        Items = g.ToList()
                    })
                    .ToList();

            default:
                return [new TicketGroupDto { Key = "all", Label = "전체", Count = items.Count, Items = items }];
        }
    }

    private async Task<Dictionary<(TicketType, TicketPriority), SlaPolicy>> GetSlaPolicyLookupAsync(CancellationToken ct)
    {
        var policies = await _db.SlaPolicies.AsNoTracking().ToListAsync(ct);
        return policies.ToDictionary(p => (p.Type, p.Priority));
    }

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
