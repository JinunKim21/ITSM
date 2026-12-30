using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Observers;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.StatusWorkflow;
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

    /// <summary>상세 모달의 "저장": 일반 필드·상태·핑퐁 사유·담당자·참조자를 한 트랜잭션으로 바꾼다.</summary>
    /// <param name="actorUserId">변경한 사람 = 현재 로그인 사용자(상태 이벤트·변경 이력의 행위자). 컨트롤러가 넘긴다.</param>
    /// <param name="expectedVersion">클라이언트가 보고 있던 버전(If-Match). null이면 검사 안 함. 다르면 VersionConflictException(→ 409).</param>
    Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, int actorUserId, UpdateTicketRequest request, byte[]? expectedVersion = null, CancellationToken ct = default);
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
            .Include(t => t.System)
            .Include(t => t.Category)
            .Include(t => t.Assignees).ThenInclude(a => a.User)
            .Include(t => t.Observers).ThenInclude(o => o.User)
            .Include(t => t.Comments).ThenInclude(c => c.Author)
            .Include(t => t.Comments).ThenInclude(c => c.Mentions)
            .Include(t => t.StatusEvents).ThenInclude(e => e.ChangedBy)
            .Include(t => t.FieldChanges).ThenInclude(c => c.ChangedBy)
            .Include(t => t.Attachments).ThenInclude(a => a.AddedBy)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket == null) return null;

        var now = DateTime.UtcNow;
        var calendar = await _sla.GetCalendarAsync(ct);
        var pausedDuration = await _sla.CalculatePausedDurationAsync(ticketId, now, calendar, ct);
        var slaPolicies = await _sla.GetPolicyLookupAsync(ct);

        // 상세는 여러 기능(담당자·참조자·상태 변경)이 변경 후 응답으로도 돌려주므로,
        // 내부 메모를 볼 수 있는지는 호출자마다 넘기지 않고 여기서 현재 사용자로 판단한다.
        var viewer = await _currentUser.GetAsync(ct);
        return TicketDetailMapper.Map(ticket, pausedDuration, slaPolicies, calendar, viewer);
    }

    public async Task<ServiceResult<TicketDetailDto>> CreateTicketAsync(int createdByUserId, CreateTicketRequest request, CancellationToken ct = default)
    {
        var saved = await DbRetry.InTransactionAsync(_db,
            token => SaveNewTicketAsync(createdByUserId, request, token),
            // Id는 롤백돼도 다시 쓰이지 않으므로, 있으면 방금 만든 티켓이다(CreatedAt은 만일을 위한 확인).
            async r => r.Value is { } t && await _db.Tickets.AnyAsync(x => x.Id == t.Id && x.CreatedAt == t.CreatedAt),
            ct);
        if (!saved.Succeeded)
            return ServiceResult<TicketDetailDto>.Fail(saved.Error!, saved.ErrorType);

        // 저장된 뒤에는 요청이 취소돼도 끝까지 간다 — 호출자가 알림 메일을 만들 수 있게.
        var detail = await GetTicketDetailAsync(saved.Value!.Id, CancellationToken.None);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    /// <summary>검사 + 저장. DbRetry가 트랜잭션 안에서 부르며, 순간 끊김이면 처음부터 다시 불린다.</summary>
    private async Task<ServiceResult<Ticket>> SaveNewTicketAsync(int createdByUserId, CreateTicketRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<Ticket>.Fail(Messages.TitleRequired);
        if (string.IsNullOrWhiteSpace(request.Description))
            return ServiceResult<Ticket>.Fail(Messages.DescriptionRequired);
        if (request.Title.Trim().Length > InputLimits.Title)
            return ServiceResult<Ticket>.Fail(Messages.TitleTooLong(InputLimits.Title));
        if (request.Description.Length > InputLimits.Description)
            return ServiceResult<Ticket>.Fail(Messages.DescriptionTooLong(InputLimits.Description));
        if (HasEmptyItem(request.Assignees) || HasEmptyItem(request.Observers) || HasEmptyItem(request.Attachments))
            return ServiceResult<Ticket>.Fail(Messages.EmptyListItem);

        var requester = await _db.Users.FindAsync([request.RequesterId], ct);
        if (requester == null)
            return ServiceResult<Ticket>.Fail(Messages.RequesterNotFound(request.RequesterId), ServiceErrorType.NotFound);

        // 시스템·카테고리는 사용 중인 항목만 고를 수 있다(관리자가 "사용 안 함"으로 바꾼 항목은 기존 티켓에만 남음).
        if (!await _db.TicketSystems.AnyAsync(s => s.Id == request.SystemId && s.IsActive, ct))
            return ServiceResult<Ticket>.Fail(Messages.SystemUnavailable);
        if (!await _db.TicketCategories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive, ct))
            return ServiceResult<Ticket>.Fail(Messages.CategoryUnavailable);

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
                return ServiceResult<Ticket>.Fail(
                    Messages.MembersNotFound(missing), ServiceErrorType.NotFound);
        }

        var now = DateTime.UtcNow;
        var attachments = new List<TicketAttachment>();
        foreach (var a in request.Attachments ?? [])
        {
            var attachment = AttachmentRules.Create(a, createdByUserId, now, out var error);
            if (attachment == null) return ServiceResult<Ticket>.Fail(error!);
            attachments.Add(attachment);
        }

        // 대표 담당자는 정확히 한 명(IX_TicketAssignee_OnePrimaryPerTicket): IsPrimary로 표시된 첫 항목, 없으면 첫 항목.
        var primaryUserId = assigneeRequests.FirstOrDefault(a => a.IsPrimary)?.UserId
            ?? assigneeRequests.FirstOrDefault()?.UserId;

        // 번호 확인 → 저장 사이에 다른 등록이 끼어들지 못하게 잠근다. 잠금은 트랜잭션이 끝날 때 풀린다.
        await LockTicketNumberingAsync(ct);

        var ticket = new Ticket
        {
            TicketNumber = await GenerateTicketNumberAsync(ct),
            Title = request.Title.Trim(),
            Description = request.Description,
            RequesterId = request.RequesterId,
            SystemId = request.SystemId,
            CategoryId = request.CategoryId,
            Status = TicketStatus.Received,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var a in assigneeRequests)
            ticket.Assignees.Add(new TicketAssignee { UserId = a.UserId, AssignedAt = now, IsPrimary = a.UserId == primaryUserId });
        foreach (var o in observerRequests)
            ticket.Observers.Add(new TicketObserver { UserId = o.UserId, AddedAt = now });
        foreach (var a in attachments)
            ticket.Attachments.Add(a);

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

        return ServiceResult<Ticket>.Success(ticket);
    }

    public async Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(int ticketId, int actorUserId, UpdateTicketRequest request, byte[]? expectedVersion = null, CancellationToken ct = default)
    {
        var saved = await DbRetry.InTransactionAsync(_db,
            token => SaveUpdateAsync(ticketId, actorUserId, request, expectedVersion, token),
            // 버전이 방금 저장한 값이면 커밋된 것. 확인 없이 다시 하면 내 저장 때문에 버전이 달라져 충돌(409)로 잘못 안내된다.
            async r => r.Value is { } t && await _db.Tickets.AnyAsync(x => x.Id == t.Id && x.RowVersion == t.RowVersion),
            ct);
        if (!saved.Succeeded)
            return ServiceResult<TicketDetailDto>.Fail(saved.Error!, saved.ErrorType);

        // 저장된 뒤에는 요청이 취소돼도 끝까지 간다 — 호출자가 알림 메일을 만들 수 있게(생성과 같은 이유).
        var detail = await GetTicketDetailAsync(ticketId, CancellationToken.None);
        return ServiceResult<TicketDetailDto>.Success(detail!, saved.Changes);
    }

    /// <summary>검사 + 저장. DbRetry가 트랜잭션 안에서 부르며, 순간 끊김이면 처음부터 다시 불린다.</summary>
    private async Task<ServiceResult<Ticket>> SaveUpdateAsync(int ticketId, int actorUserId, UpdateTicketRequest request, byte[]? expectedVersion, CancellationToken ct)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Assignees)
            .Include(t => t.Observers)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null)
            return ServiceResult<Ticket>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);

        // 업무 규칙 검사보다 먼저: 오래된 화면에서 보낸 저장은 "규칙 위반"이 아니라 충돌(409)로 안내한다.
        TicketVersion.EnsureMatches(ticket, expectedVersion);

        // 종료된 티켓은 읽기 전용(댓글·첨부·담당자 추가·상태 변경 API도 같은 규칙).
        if (ticket.Status == TicketStatus.Closed)
            return ServiceResult<Ticket>.Fail(Messages.TicketClosed);

        // ---- 1) 전부 검사 (아직 아무것도 바꾸지 않음) ----
        if (request.Title != null && string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<Ticket>.Fail(Messages.TitleEmpty);
        if (request.Description != null && string.IsNullOrWhiteSpace(request.Description))
            return ServiceResult<Ticket>.Fail(Messages.DescriptionEmpty);
        if (request.Title != null && request.Title.Trim().Length > InputLimits.Title)
            return ServiceResult<Ticket>.Fail(Messages.TitleTooLong(InputLimits.Title));
        // 제한이 생기기 전의 긴 내용을 그대로 다시 보내는 것은 변경이 아니므로 막지 않는다.
        if (request.Description != null && request.Description != ticket.Description && request.Description.Length > InputLimits.Description)
            return ServiceResult<Ticket>.Fail(Messages.DescriptionTooLong(InputLimits.Description));
        if (HasEmptyItem(request.Assignees) || HasEmptyItem(request.Observers))
            return ServiceResult<Ticket>.Fail(Messages.EmptyListItem);

        // 지금 값과 다른 시스템·카테고리로 바꿀 때만 사용 중인지 검사한다(사용 안 함이 된 지금 값은 그대로 둘 수 있음).
        if (request.SystemId is { } newSystemId && newSystemId != ticket.SystemId
            && !await _db.TicketSystems.AnyAsync(s => s.Id == newSystemId && s.IsActive, ct))
            return ServiceResult<Ticket>.Fail(Messages.SystemUnavailable);
        if (request.CategoryId is { } newCategoryId && newCategoryId != ticket.CategoryId
            && !await _db.TicketCategories.AnyAsync(c => c.Id == newCategoryId && c.IsActive, ct))
            return ServiceResult<Ticket>.Fail(Messages.CategoryUnavailable);

        var memberIds = (request.Assignees?.Select(a => a.UserId) ?? [])
            .Concat(request.Observers?.Select(o => o.UserId) ?? [])
            .Distinct()
            .ToList();
        if (memberIds.Count > 0)
        {
            var existing = await _db.Users.Where(u => memberIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
            var missing = memberIds.Except(existing).ToList();
            if (missing.Count > 0)
                return ServiceResult<Ticket>.Fail(Messages.UserIdsNotFound(missing), ServiceErrorType.NotFound);
        }

        // ---- 2) 적용 ----
        var now = DateTime.UtcNow;
        var statusBefore = ticket.Status;
        var assigneeIdsBefore = ticket.Assignees.Select(a => a.UserId).ToHashSet();
        var fieldsBefore = FieldChangeRecorder.Capture(ticket);
        var changed = false;

        // 상태 규칙 검사(StatusChange)도 실패하면 아무것도 바꾸지 않으므로, 일반 필드보다 먼저 한다.
        var statusError = StatusChange.Apply(_db, ticket, actorUserId, request.Status, request.StatusReason,
            request.UpdatePingPongReason, request.PingPongReason, now, out var statusChanged);
        if (statusError != null)
            return ServiceResult<Ticket>.Fail(statusError);
        changed |= statusChanged;

        if (request.Title != null && request.Title.Trim() != ticket.Title) { ticket.Title = request.Title.Trim(); changed = true; }
        if (request.Description != null && request.Description != ticket.Description) { ticket.Description = request.Description; changed = true; }
        if (request.SystemId is { } systemId && systemId != ticket.SystemId) { ticket.SystemId = systemId; changed = true; }
        if (request.CategoryId is { } categoryId && categoryId != ticket.CategoryId) { ticket.CategoryId = categoryId; changed = true; }

        // 담당자 동기화는 대표 담당자 유니크 인덱스 때문에 중간 저장이 있을 수 있다(그래서 트랜잭션 안에서 돈다).
        // 마지막 저장에서 동시 수정 충돌(RowVersion)이 나면 커밋되지 않으므로 전부 되돌아간다.
        if (request.Assignees != null)
            changed |= await AssigneeSync.ApplyAsync(_db, ticket, request.Assignees, now, ct);

        if (request.Assignees != null || request.Observers != null)
        {
            var assigneeIds = request.Assignees?.Select(a => a.UserId).ToHashSet()
                ?? ticket.Assignees.Select(a => a.UserId).ToHashSet();
            var observerIds = request.Observers?.Select(o => o.UserId)
                ?? ticket.Observers.Select(o => o.UserId);
            changed |= ObserverSync.Apply(_db, ticket, observerIds, assigneeIds, now);
        }

        if (changed)
        {
            await FieldChangeRecorder.RecordAsync(_db, ticket, fieldsBefore, actorUserId, now, ct);
            ticket.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
        }

        var changes = !changed ? null : new TicketChanges(
            request.Assignees?.Select(a => a.UserId).Distinct().Where(id => !assigneeIdsBefore.Contains(id)).ToList() ?? [],
            ticket.Status != statusBefore ? ticket.Status : null,
            request.StatusReason);
        return ServiceResult<Ticket>.Success(ticket, changes);
    }

    /// <summary>JSON 배열에 null이 섞여 왔는지([null]) — 형식상 null이 아니어도 역직렬화는 막지 않는다.</summary>
    private static bool HasEmptyItem<T>(List<T>? items) where T : class => items?.Any(x => x is null) == true;

    /// <summary>
    /// 티켓 등록끼리만 줄을 세우는 SQL Server 앱 잠금(테이블은 잠그지 않아 조회·수정과는 줄을 서지 않음).
    /// DB가 잡는 잠금이라 서버가 여러 대여도 동작한다. 10초 안에 못 얻으면 예외.
    /// </summary>
    private Task LockTicketNumberingAsync(CancellationToken ct) =>
        _db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'TicketNumber', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not acquire the ticket numbering lock.', 1;
            """, ct);

    /// <summary>"HD-" 뒤 숫자 중 최댓값 + 1. 반드시 <see cref="LockTicketNumberingAsync"/> 다음에, 같은 트랜잭션에서 부를 것.</summary>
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
