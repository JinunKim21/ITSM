namespace Itsm.Api.Shared;

/// <summary>지원하는 화면·알림 언어. 프론트 shared/i18n의 SUPPORTED_LANGUAGES와 맞출 것.</summary>
public static class SupportedLocales
{
    public const string Default = "ko";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { "ko", "en" };
}
