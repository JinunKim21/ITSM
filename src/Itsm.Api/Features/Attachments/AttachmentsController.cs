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

    // POST /api/tickets/{id}/attachments   { url, name? }
    [HttpPost("{id:int}/attachments")]
    public async Task<ActionResult<TicketDetailDto>> Add(int id, AddAttachmentRequest request, CancellationToken ct)
    {
        var me = await GetCurrentUserAsync(ct);
        if (me == null) return UnauthorizedUser();

        return OkOrError(await _attachments.AddAsync(id, me.Id, request, ct));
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
