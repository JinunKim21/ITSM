using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Attachments;

/// <summary>
/// 티켓 첨부 링크 추가·삭제. 상세 모달에서 추가하면 바로 저장된다("저장" 버튼과 별개 — 댓글 "등록"처럼).
/// 첨부는 티켓 행(UpdatedAt·RowVersion)을 건드리지 않는다: 누가 링크를 추가했다고 다른 사람의 저장 전 편집이
/// "다른 사용자가 먼저 수정" 충돌로 버려지지 않게(댓글과 같은 방식).
/// </summary>
public interface IAttachmentService
{
    /// <param name="addedById">추가한 사람 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    Task<ServiceResult<TicketDetailDto>> AddAsync(int ticketId, int addedById, AddAttachmentRequest request, CancellationToken ct = default);

    /// <summary>추가한 사람·그 티켓 담당자·관리자만(아니면 403). 링크만 지우고 원본 파일은 그대로다.</summary>
    Task<ServiceResult<TicketDetailDto>> DeleteAsync(int ticketId, int attachmentId, User actor, CancellationToken ct = default);
}

public class AttachmentService : IAttachmentService
{
    private readonly AppDbContext _db;
    private readonly ITicketService _tickets;

    public AttachmentService(AppDbContext db, ITicketService tickets)
    {
        _db = db;
        _tickets = tickets;
    }

    public async Task<ServiceResult<TicketDetailDto>> AddAsync(int ticketId, int addedById, AddAttachmentRequest request, CancellationToken ct = default)
    {
        var status = await _db.Tickets.Where(t => t.Id == ticketId).Select(t => (TicketStatus?)t.Status).FirstOrDefaultAsync(ct);
        if (status == null)
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);
        if (status == TicketStatus.Closed)
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketClosed);

        var attachment = AttachmentRules.Create(request, addedById, DateTime.UtcNow, out var error);
        if (attachment == null)
            return ServiceResult<TicketDetailDto>.Fail(error!);

        attachment.TicketId = ticketId;
        _db.TicketAttachments.Add(attachment);
        await _db.SaveChangesAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<ServiceResult<TicketDetailDto>> DeleteAsync(int ticketId, int attachmentId, User actor, CancellationToken ct = default)
    {
        var attachment = await _db.TicketAttachments
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, ct);
        if (attachment == null)
            return ServiceResult<TicketDetailDto>.Fail(Messages.AttachmentNotFound, ServiceErrorType.NotFound);

        if (await _db.Tickets.AnyAsync(t => t.Id == ticketId && t.Status == TicketStatus.Closed, ct))
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketClosed);

        var assignees = await _db.TicketAssignees.Where(a => a.TicketId == ticketId).ToListAsync(ct);
        if (!AttachmentRules.CanDelete(attachment, assignees, actor))
            return ServiceResult<TicketDetailDto>.Fail(Messages.AttachmentDeleteForbidden, ServiceErrorType.Forbidden);

        _db.TicketAttachments.Remove(attachment);
        await _db.SaveChangesAsync(ct);

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }
}
