using Itsm.Api.Domain;
using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.WebUtilities;

namespace Itsm.Api.Features.Attachments;

/// <summary>첨부 링크 규칙(주소 검사·이름 찾기·삭제 권한). 서비스와 상세 DTO 변환이 함께 쓴다.</summary>
public static class AttachmentRules
{
    public const int MaxUrlLength = 2000;
    public const int MaxNameLength = 300;

    /// <summary>
    /// http/https 절대 주소만 받는다(javascript:, file: 등은 화면에서 눌렀을 때 위험하거나 열리지 않음).
    /// "https://회사주소@다른사이트"처럼 진짜 목적지를 헷갈리게 하는 주소도 거부한다.
    /// </summary>
    public static bool TryParseUrl(string? raw, out Uri url)
    {
        url = null!;
        if (!Uri.TryCreate(raw?.Trim(), UriKind.Absolute, out var parsed)) return false;
        if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) return false;
        if (parsed.Host.Length == 0 || parsed.UserInfo.Length > 0) return false;
        url = parsed;
        return true;
    }

    /// <summary>요청을 검사해 저장할 첨부를 만든다(TicketId는 호출자가 정함). 올바르지 않으면 null과 오류 메시지. 상세의 추가와 티켓 생성이 함께 쓴다.</summary>
    public static TicketAttachment? Create(AddAttachmentRequest? request, int addedById, DateTime now, out string? error)
    {
        if (!TryParseUrl(request?.Url, out var url))
        {
            error = Messages.InvalidAttachmentUrl;
            return null;
        }
        if (url.AbsoluteUri.Length > MaxUrlLength)
        {
            error = Messages.AttachmentUrlTooLong(MaxUrlLength);
            return null;
        }

        error = null;
        var name = CleanName(request!.Name);
        return new TicketAttachment
        {
            Name = name.Length > 0 ? name : NameFromUrl(url),
            Url = url.AbsoluteUri,
            AddedById = addedById,
            AddedAt = now,
        };
    }

    /// <summary>
    /// 주소에서 보여줄 이름을 찾는다. SharePoint 주소 형태별로:
    /// Doc.aspx?...&amp;file=이름.xlsx → file, AllItems.aspx?id=/sites/.../폴더 → id의 마지막 칸, .../이름.xlsx → 마지막 칸.
    /// "링크 복사"로 만든 공유 링크(/:x:/s/.../Eabc)에는 이름이 없어서 사이트 주소(호스트)를 쓴다.
    /// </summary>
    public static string NameFromUrl(Uri url)
    {
        var query = QueryHelpers.ParseQuery(url.Query);
        if (url.AbsolutePath.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase))
        {
            var file = CleanName(query.GetValueOrDefault("file").ToString());
            if (file.Length > 0) return file;
            var item = CleanName(LastSegment(query.GetValueOrDefault("id").ToString()));
            if (item.Length > 0) return item;
        }

        var last = CleanName(Uri.UnescapeDataString(LastSegment(url.AbsolutePath)));
        return Path.HasExtension(last) && !last.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase) ? last : url.Host;
    }

    /// <summary>제어문자·앞뒤 공백을 정리하고 최대 길이로 자른 이름. 남는 게 없으면 빈 문자열.</summary>
    public static string CleanName(string? raw)
    {
        var name = new string((raw ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    private static string LastSegment(string path)
    {
        path = path.TrimEnd('/');
        return path[(path.LastIndexOf('/') + 1)..];
    }

    /// <summary>삭제 가능: 추가한 사람, 그 티켓의 담당자, 관리자.</summary>
    public static bool CanDelete(TicketAttachment attachment, IEnumerable<TicketAssignee> assignees, User? viewer) =>
        viewer != null
        && (viewer.IsAdmin
            || attachment.AddedById == viewer.Id
            || assignees.Any(a => a.UserId == viewer.Id));
}
