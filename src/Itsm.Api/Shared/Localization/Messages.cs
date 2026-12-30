using System.Globalization;

namespace Itsm.Api.Shared.Localization;

/// <summary>
/// 한국어·영어 한 쌍. 읽는 순간의 요청 언어(<see cref="CultureInfo.CurrentUICulture"/>)에 맞는 쪽을 돌려준다.
/// 요청 언어는 Program.cs의 UseRequestLocalization이 Accept-Language 헤더(프론트가 모든 요청에 붙임)로 정한다.
/// 요청 밖(백그라운드 작업)에서는 기본 언어(한국어) — Program.cs가 DefaultThreadCurrentUICulture를 ko로 둔다.
/// </summary>
public readonly record struct LocalizedText(string Ko, string En)
{
    public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";

    public string Current => IsEnglish ? En : Ko;

    /// <summary>요청 언어가 아니라 정해진 언어로(알림 메일 — 받는 사람의 User.Locale). 모르는 값·null은 기본(한국어).</summary>
    public string For(string? locale) => string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase) ? En : Ko;

    public override string ToString() => Current;
}

/// <summary>
/// 서버가 사용자에게 보내는 문구(오류 메시지 { message }). 문구마다 한국어·영어를 나란히 적어서
/// 한쪽 번역이 빠지면 컴파일이 안 되게 했다(프론트 locales/ko.ts가 en.ts와 같은 키를 강제하는 것과 같은 목적).
/// 새 오류 메시지는 서비스에 문자열을 직접 쓰지 말고 여기에 추가할 것.
/// 로그·예외 메시지(개발자용)와 DB에 저장되는 문구(상태 변경 사유 등)는 여기 대상이 아니다.
/// </summary>
public static class Messages
{
    private static string T(string ko, string en) => new LocalizedText(ko, en).Current;

    private static string Ids(IEnumerable<int> ids) => string.Join(", ", ids);

    // ---- 공통 ----
    public static string UnexpectedError(string errorId) => T(
        $"서버에서 문제가 발생했습니다. 잠시 후 다시 시도해 주세요. (오류 번호 {errorId})",
        $"Something went wrong on the server. Please try again in a moment. (Error ID {errorId})");
    public static string LoginRequired => T("로그인 사용자를 확인할 수 없습니다.", "We couldn't identify the signed-in user.");
    public static string LoginNotConfigured => T("로그인(Entra ID)이 설정되지 않았습니다.", "Sign-in (Entra ID) is not configured.");
    public static string AdminOnly => T("관리자만 사용할 수 있습니다.", "Only administrators can do this.");
    public static string TicketNotFound => T("티켓을 찾을 수 없습니다.", "Ticket not found.");
    public static string UserNotFound => T("사용자를 찾을 수 없습니다.", "User not found.");
    public static string UserIdNotFound(int id) => T($"UserId {id}에 해당하는 사용자가 없습니다.", $"No user with UserId {id}.");
    public static string UserIdsNotFound(IEnumerable<int> ids) => T($"UserId {Ids(ids)}에 해당하는 사용자가 없습니다.", $"No user with UserId {Ids(ids)}.");

    // ---- 사용자 검색(회사 디렉터리) ----
    public static string DirectoryNotConfigured => T("회사 디렉터리(Microsoft Graph) 연결이 설정되지 않았습니다.", "The company directory (Microsoft Graph) is not configured.");
    public static string DirectoryUnavailable => T("회사 디렉터리에서 사용자를 가져오지 못했습니다. 잠시 후 다시 시도해 주세요.", "Couldn't reach the company directory. Please try again shortly.");
    public static string DirectoryUserNotFound => T("회사 디렉터리에서 사용자를 찾을 수 없습니다(퇴사·사용 중지된 계정일 수 있음).", "User not found in the company directory (the account may be disabled).");
    public static string InvalidDirectoryId => T("디렉터리 사용자 ID 형식이 올바르지 않습니다.", "Invalid directory user ID.");
    public static string InvalidIfMatch => T(
        "If-Match 헤더 형식이 올바르지 않습니다. 티켓 응답의 version 값을 그대로 보내 주세요.",
        "The If-Match header is malformed. Send the version value from the ticket response as is.");
    public static string VersionConflict => T(
        "다른 사용자가 먼저 이 티켓을 수정했습니다. 최신 내용을 확인한 뒤 다시 시도해 주세요.",
        "Someone else changed this ticket first. Check the latest version and try again.");
    public static string InvalidEnumValue(string value, string typeName) => T(
        $"'{value}'은(는) 유효한 {typeName} 값이 아닙니다.",
        $"'{value}' is not a valid {typeName} value.");
    public static string InvalidGroupLimits => T(
        "groupLimits는 '그룹키:건수,그룹키:건수' 형식이어야 합니다(건수는 1 이상).",
        "groupLimits must look like 'groupKey:count,groupKey:count' (count of 1 or more).");

    public static string InvalidRequest(IEnumerable<string> fields)
    {
        var names = string.Join(", ", fields);
        return names.Length == 0
            ? T("요청 형식이 올바르지 않습니다.", "The request is malformed.")
            : T($"요청 형식이 올바르지 않습니다: {names}", $"The request is malformed: {names}");
    }
    public static string EmptyListItem => T("담당자·참조자·첨부 링크 목록에 빈 값이 있습니다.", "The assignee, observer or link list contains an empty item.");

    // ---- 티켓 ----
    public static string TicketClosed => T("종료된 티켓은 수정하거나 댓글을 남길 수 없습니다.", "Closed tickets can't be changed or commented on.");
    public static string TitleTooLong(int max) => T($"제목은 {max:N0}자까지 입력할 수 있습니다.", $"The title can be up to {max:N0} characters.");
    public static string DescriptionTooLong(int max) => T($"요청 내용은 {max:N0}자까지 입력할 수 있습니다.", $"The request details can be up to {max:N0} characters.");
    public static string TitleRequired => T("Title은 필수입니다.", "Title is required.");
    public static string DescriptionRequired => T("Description은 필수입니다.", "Description is required.");
    public static string TitleEmpty => T("Title은 비워둘 수 없습니다.", "Title can't be empty.");
    public static string DescriptionEmpty => T("Description은 비워둘 수 없습니다.", "Description can't be empty.");
    public static string RequesterNotFound(int id) => T($"RequesterId {id}에 해당하는 사용자가 없습니다.", $"No user with RequesterId {id}.");
    public static string MembersNotFound(IEnumerable<int> ids) => T(
        $"담당자/참조자 UserId {Ids(ids)}에 해당하는 사용자가 없습니다.",
        $"No assignee/observer user with UserId {Ids(ids)}.");
    public static string SystemUnavailable => T("선택한 시스템이 없거나 사용하지 않는 시스템입니다.", "The selected system doesn't exist or is no longer in use.");
    public static string CategoryUnavailable => T("선택한 카테고리가 없거나 사용하지 않는 카테고리입니다.", "The selected category doesn't exist or is no longer in use.");

    // ---- 상태 전이 ----
    public static string StatusReasonTooLong(int max) => T($"사유는 {max:N0}자까지 입력할 수 있습니다.", $"The reason can be up to {max:N0} characters.");
    public static string TransitionNotAllowed(object from, object to) => T($"{from} -> {to} 전이는 허용되지 않습니다.", $"Transition {from} -> {to} is not allowed.");
    public static string ReopenReasonRequired => T("Reopened로 전이하려면 Reason이 필수입니다.", "A Reason is required to reopen a ticket.");
    public static string PingPongOnlyInProgress => T("PingPongReason은 InProgress 상태에서만 설정할 수 있습니다.", "PingPongReason can only be set while the ticket is InProgress.");
    public static string NothingToChange => T(
        "변경할 내용이 없습니다 (Status가 동일하고 PingPongReason 변경 요청도 없습니다).",
        "Nothing to change (Status is the same and no PingPongReason change was requested).");

    // ---- 댓글 ----
    public static string CommentTooLong(int max) => T($"댓글은 {max:N0}자까지 입력할 수 있습니다.", $"A comment can be up to {max:N0} characters.");
    public static string CommentBodyRequired => T("Body는 비워둘 수 없습니다.", "Body can't be empty.");
    public static string MentionedUserNotFound => T("MentionedUserIds에 존재하지 않는 사용자가 포함되어 있습니다.", "MentionedUserIds contains a user that doesn't exist.");
    public static string InternalNoteAssigneesOnly => T("내부 메모는 이 티켓의 담당자만 작성할 수 있습니다.", "Only this ticket's assignees can write internal notes.");
    public static string InternalNoteMentionAssigneesOnly => T("내부 메모에서는 이 티켓의 담당자만 멘션할 수 있습니다.", "Internal notes can only mention this ticket's assignees.");
    public static string AuthorNotFound(int id) => T($"작성자 UserId {id}에 해당하는 사용자가 없습니다.", $"No author with UserId {id}.");

    // ---- 첨부 링크 ----
    public static string AttachmentNotFound => T("첨부 링크를 찾을 수 없습니다.", "Attached link not found.");
    public static string InvalidAttachmentUrl => T(
        "http:// 또는 https://로 시작하는 올바른 링크를 넣어 주세요.",
        "Enter a valid link that starts with http:// or https://.");
    public static string AttachmentUrlTooLong(int max) => T($"링크는 {max}자까지 넣을 수 있습니다.", $"A link can be up to {max} characters.");
    public static string AttachmentDeleteForbidden => T(
        "첨부 링크는 추가한 사람, 이 티켓의 담당자, 관리자만 삭제할 수 있습니다.",
        "Only the person who added it, this ticket's assignees, or an administrator can delete an attached link.");

    // ---- 저장된 뷰 ----
    public static string ViewNameTooLong(int max) => T($"뷰 이름은 {max:N0}자까지 입력할 수 있습니다.", $"A view name can be up to {max:N0} characters.");
    public static string ViewFiltersTooLong(int max) => T($"FiltersJson은 {max:N0}자까지 저장할 수 있습니다.", $"FiltersJson can be up to {max:N0} characters.");
    public static string ViewNameRequired => T("Name은 필수입니다.", "Name is required.");
    public static string ViewFiltersRequired => T("FiltersJson은 필수입니다.", "FiltersJson is required.");
    public static string SavedViewNotFound => T("저장된 뷰를 찾을 수 없습니다.", "Saved view not found.");

    // ---- 내 정보 ----
    public static string UnknownTimeZone => T("알 수 없는 시간대입니다.", "Unknown time zone.");
    public static string UnsupportedLocale => T("지원하지 않는 언어입니다.", "Unsupported language.");

    // ---- 관리자 ----
    public static string SlaResolutionRange(int max) => T($"해결 목표는 1~{max}시간 사이여야 합니다.", $"The resolution target must be between 1 and {max} hours.");
    public static string SlaAutoCloseRange(int max) => T($"자동 종료 기한은 1~{max}일 사이여야 합니다.", $"The auto-close period must be between 1 and {max} days.");
    public static string SlaPolicyNotFound => T("SLA 정책을 찾을 수 없습니다.", "SLA policy not found.");
    public static string SettingNotFound => T("알 수 없는 설정입니다.", "Unknown setting.");
    public static string SettingOutOfRange(string label, int min, int max, string unit) => T(
        $"{label}은(는) {min}~{max}{unit} 사이여야 합니다.",
        $"{label} must be between {min} and {max} {unit}.");
    public static string ClassificationNotFound => T("항목을 찾을 수 없습니다.", "Item not found.");
    public static string ClassificationNameRequired => T("이름은 필수입니다.", "Name is required.");
    public static string ClassificationNameTooLong(int max) => T($"이름은 {max}자까지 입력할 수 있습니다.", $"Name can be up to {max} characters.");
    public static string ClassificationNameDuplicate(string name) => T($"'{name}'은(는) 이미 있는 이름입니다.", $"'{name}' already exists.");
    public static string LastActiveClassification => T(
        "사용 중인 항목이 하나는 있어야 합니다. 다른 항목을 먼저 사용으로 바꾸세요.",
        "At least one item must stay in use. Turn another item on first.");
    public static string ClassificationOrderInvalid => T(
        "순서에는 목록의 모든 항목이 한 번씩 있어야 합니다.",
        "The order must list every item exactly once.");
    public static string HolidayNotFound => T("등록된 휴일을 찾을 수 없습니다.", "Holiday not found.");
    public static string HolidayYearRange(int min, int max) => T($"휴일은 {min}~{max}년 날짜만 다룰 수 있습니다.", $"Holidays must be between {min} and {max}.");
    public static string HolidayOnWeekend => T("토·일요일은 이미 SLA에서 빠지므로 등록할 필요가 없습니다.", "Weekends are already excluded from the SLA, so there's no need to add this date.");
    public static string HolidayDuplicate(string name) => T($"이미 휴일인 날짜입니다: {name}", $"This date is already a holiday: {name}");
    public static string LastAdminCannotBeRemoved => T(
        "마지막 관리자는 해제할 수 없습니다. 다른 사람을 먼저 관리자로 지정하세요.",
        "You can't remove the last administrator. Make someone else an administrator first.");

    // ---- 내보내기 ----
    public static string InvalidExportFormat(string format) => T(
        $"'{format}'(으)로는 내보낼 수 없습니다. xlsx 또는 csv만 됩니다.",
        $"Can't export as '{format}'. Use xlsx or csv.");
}
