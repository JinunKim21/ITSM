using Itsm.Api.Shared.Localization;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Itsm.Api.Features.Attachments;

[Route("api/tickets")]
public class AttachmentsController : ApiControllerBase
{
    private readonly IAttachmentService _attachments;

    public AttachmentsController(IAttachmentService attachments)
    {
        _attachments = attachments;
    }

    // POST /api/tickets/{id}/attachments   (multipart/form-data, 필드 이름 "files", 여러 개 가능)
    // 요청 전체 상한만 여기서 걸고, 파일 하나의 상한(관리자 설정)은 서비스가 검사한다.
    [HttpPost("{id:int}/attachments")]
    [RequestSizeLimit(AttachmentRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentRules.MaxRequestBytes)]
    public async Task<ActionResult<TicketDetailDto>> Upload(int id, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        var uploads = files
            .Select(f => new AttachmentUpload(f.FileName, f.Length, f.OpenReadStream))
            .ToList();
        return OkOrError(await _attachments.UploadAsync(id, me.Id, uploads, ct));
    }

    // GET /api/tickets/{id}/attachments/{attachmentId}/download
    // 항상 "내려받기"(Content-Disposition: attachment)로 준다 — 올린 HTML/SVG가 이 사이트 안에서 열려 스크립트가 도는 일을 막기 위해.
    [HttpGet("{id:int}/attachments/{attachmentId:int}/download")]
    public async Task<IActionResult> Download(int id, int attachmentId, CancellationToken ct)
    {
        var file = await _attachments.OpenAsync(id, attachmentId, ct);
        if (file == null) return NotFound(new { message = Messages.AttachmentNotFound });

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    // DELETE /api/tickets/{id}/attachments/{attachmentId}
    [HttpDelete("{id:int}/attachments/{attachmentId:int}")]
    public async Task<ActionResult<TicketDetailDto>> Delete(int id, int attachmentId, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        return OkOrError(await _attachments.DeleteAsync(id, attachmentId, me, ct));
    }
}
