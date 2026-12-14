using Itsm.Api.Domain;
using Microsoft.AspNetCore.StaticFiles;

namespace Itsm.Api.Features.Attachments;

/// <summary>첨부파일 규칙(허용 형식·이름 정리·삭제 권한). 서비스와 상세 DTO 변환이 함께 쓴다.</summary>
public static class AttachmentRules
{
    /// <summary>한 번에 올릴 수 있는 파일 수.</summary>
    public const int MaxFilesPerUpload = 10;

    /// <summary>업로드 요청 전체 크기 상한(파일 크기 설정의 최대 100MB × 여유). 파일 하나의 상한은 관리자 설정 Attachments.MaxFileSizeMB.</summary>
    public const long MaxRequestBytes = 300L * 1024 * 1024;

    /// <summary>
    /// 실행 파일·스크립트는 받지 않는다. 내려받는 사람이 실수로 실행하는 사고를 막기 위해서.
    /// 스크립트를 공유해야 하면 zip으로 묶어 올리도록 안내한다.
    /// </summary>
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".com", ".scr", ".msi", ".msp", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe",
        ".js", ".jse", ".wsf", ".wsh", ".hta", ".cpl", ".jar", ".lnk", ".reg", ".sh",
    };

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public static bool IsBlocked(string fileName) => BlockedExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>경로를 떼고 앞뒤 공백·제어문자를 정리한 파일 이름(최대 300자, 확장자 유지).</summary>
    public static string CleanFileName(string? raw)
    {
        // 브라우저마다 "C:\fakepath\a.png"처럼 경로가 붙어 올 수 있어 \와 / 둘 다 기준으로 자른다.
        var name = (raw ?? "").Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0) name = "file";
        if (name.Length > 300)
        {
            var ext = Path.GetExtension(name);
            if (ext.Length > 20) ext = "";
            name = name[..(300 - ext.Length)] + ext;
        }
        return name;
    }

    /// <summary>MIME 형식은 확장자로 서버가 정한다(클라이언트가 보낸 Content-Type은 믿지 않음).</summary>
    public static string ContentTypeFor(string fileName) =>
        ContentTypes.TryGetContentType(fileName, out var type) ? type : "application/octet-stream";

    /// <summary>삭제 가능: 올린 사람, 그 티켓의 담당자, 관리자.</summary>
    public static bool CanDelete(TicketAttachment attachment, IEnumerable<TicketAssignee> assignees, User? viewer) =>
        viewer != null
        && (viewer.IsAdmin
            || attachment.UploadedById == viewer.Id
            || assignees.Any(a => a.UserId == viewer.Id));
}
