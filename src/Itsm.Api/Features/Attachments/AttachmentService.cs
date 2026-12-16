using Itsm.Api.Shared.Localization;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Admin;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Attachments;

/// <summary>
/// 티켓 첨부파일 올리기·내려받기·삭제. 상세 모달에서 파일을 고르면 바로 올린다("저장" 버튼과 별개 — 댓글 "등록"처럼).
/// 첨부는 티켓 행(UpdatedAt·RowVersion)을 건드리지 않는다: 누가 파일을 올렸다고 다른 사람의 저장 전 편집이
/// "다른 사용자가 먼저 수정" 충돌로 버려지지 않게(댓글과 같은 방식).
/// </summary>
public interface IAttachmentService
{
    /// <param name="uploaderId">올린 사람 = 현재 로그인 사용자. 컨트롤러가 넘긴다.</param>
    Task<ServiceResult<TicketDetailDto>> UploadAsync(int ticketId, int uploaderId, IReadOnlyList<AttachmentUpload> files, CancellationToken ct = default);

    /// <summary>티켓에 속한 첨부가 아니거나 파일이 저장소에 없으면 null.</summary>
    Task<AttachmentDownload?> OpenAsync(int ticketId, int attachmentId, CancellationToken ct = default);

    /// <summary>올린 사람·그 티켓 담당자·관리자만(아니면 403).</summary>
    Task<ServiceResult<TicketDetailDto>> DeleteAsync(int ticketId, int attachmentId, User actor, CancellationToken ct = default);
}

public class AttachmentService : IAttachmentService
{
    private readonly AppDbContext _db;
    private readonly IAttachmentStorage _storage;
    private readonly IAppSettings _settings;
    private readonly ITicketService _tickets;
    private readonly ILogger<AttachmentService> _logger;

    public AttachmentService(AppDbContext db, IAttachmentStorage storage, IAppSettings settings, ITicketService tickets, ILogger<AttachmentService> logger)
    {
        _db = db;
        _storage = storage;
        _settings = settings;
        _tickets = tickets;
        _logger = logger;
    }

    public async Task<ServiceResult<TicketDetailDto>> UploadAsync(int ticketId, int uploaderId, IReadOnlyList<AttachmentUpload> files, CancellationToken ct = default)
    {
        if (!await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct))
            return ServiceResult<TicketDetailDto>.Fail(Messages.TicketNotFound, ServiceErrorType.NotFound);

        // ---- 전부 검사한 뒤 저장 (하나라도 안 되면 아무것도 올리지 않음) ----
        if (files.Count == 0)
            return ServiceResult<TicketDetailDto>.Fail(Messages.NoFilesToUpload);
        if (files.Count > AttachmentRules.MaxFilesPerUpload)
            return ServiceResult<TicketDetailDto>.Fail(Messages.TooManyFiles(AttachmentRules.MaxFilesPerUpload));

        var maxMb = await _settings.GetIntAsync(AppSettingDefinitions.AttachmentMaxFileSizeMb, ct);
        var maxBytes = maxMb * 1024L * 1024L;

        var prepared = new List<(AttachmentUpload File, string Name)>();
        foreach (var file in files)
        {
            var name = AttachmentRules.CleanFileName(file.FileName);
            if (file.Length <= 0)
                return ServiceResult<TicketDetailDto>.Fail(Messages.EmptyFile(name));
            if (file.Length > maxBytes)
                return ServiceResult<TicketDetailDto>.Fail(Messages.FileTooLarge(maxMb, name));
            if (AttachmentRules.IsBlocked(name))
                return ServiceResult<TicketDetailDto>.Fail(Messages.BlockedFileType(name));
            prepared.Add((file, name));
        }

        // ---- 저장소에 먼저 쓰고, DB 저장이 실패하면 써 둔 파일을 지운다 ----
        var now = DateTime.UtcNow;
        var saved = new List<string>();
        try
        {
            foreach (var (file, name) in prepared)
            {
                var key = $"{ticketId}/{Guid.NewGuid():N}";
                await using (var stream = file.OpenReadStream())
                    await _storage.SaveAsync(key, stream, ct);
                saved.Add(key);

                _db.TicketAttachments.Add(new TicketAttachment
                {
                    TicketId = ticketId,
                    FileName = name,
                    StorageKey = key,
                    ContentType = AttachmentRules.ContentTypeFor(name),
                    SizeBytes = file.Length,
                    UploadedById = uploaderId,
                    UploadedAt = now,
                });
            }
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var key in saved)
            {
                try { await _storage.DeleteAsync(key, CancellationToken.None); }
                catch (Exception ex) { _logger.LogWarning(ex, "업로드 실패 후 첨부파일 정리 실패: {Key}", key); }
            }
            throw;
        }

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }

    public async Task<AttachmentDownload?> OpenAsync(int ticketId, int attachmentId, CancellationToken ct = default)
    {
        var attachment = await _db.TicketAttachments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, ct);
        if (attachment == null) return null;

        var stream = await _storage.OpenReadAsync(attachment.StorageKey, ct);
        if (stream == null)
        {
            _logger.LogWarning("첨부파일 {Id}의 내용이 저장소에 없습니다: {Key}", attachment.Id, attachment.StorageKey);
            return null;
        }
        return new AttachmentDownload(attachment.FileName, attachment.ContentType, stream);
    }

    public async Task<ServiceResult<TicketDetailDto>> DeleteAsync(int ticketId, int attachmentId, User actor, CancellationToken ct = default)
    {
        var attachment = await _db.TicketAttachments
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, ct);
        if (attachment == null)
            return ServiceResult<TicketDetailDto>.Fail(Messages.AttachmentNotFound, ServiceErrorType.NotFound);

        var assignees = await _db.TicketAssignees.Where(a => a.TicketId == ticketId).ToListAsync(ct);
        if (!AttachmentRules.CanDelete(attachment, assignees, actor))
            return ServiceResult<TicketDetailDto>.Fail(Messages.AttachmentDeleteForbidden, ServiceErrorType.Forbidden);

        // DB에서 먼저 지운다. 파일 삭제가 실패해도 화면에선 사라지고, 남은 파일은 로그로 남긴다(고아 파일 — 정리 배치는 아직 없음).
        _db.TicketAttachments.Remove(attachment);
        await _db.SaveChangesAsync(ct);
        try
        {
            await _storage.DeleteAsync(attachment.StorageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "첨부파일 {Id} 내용 삭제 실패(DB 행은 삭제됨): {Key}", attachment.Id, attachment.StorageKey);
        }

        var detail = await _tickets.GetTicketDetailAsync(ticketId, ct);
        return ServiceResult<TicketDetailDto>.Success(detail!);
    }
}
