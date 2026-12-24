namespace Itsm.Api.Shared;

/// <summary>
/// 사용자가 입력하는 글의 최대 길이. 넘으면 DB까지 가지 않고 400 { message }로 답한다(전엔 DB 오류로 500).
/// 화면의 ClientApp/src/shared/lib/inputLimits.ts와 같은 값이어야 한다.
/// Title·StatusReason·SavedViewName은 DB 컬럼 길이(AppDbContext)와 같다. 나머지는 컬럼이 nvarchar(max)라 여기서만 막는다.
/// </summary>
public static class InputLimits
{
    public const int Title = 300;
    public const int Description = 20_000;
    public const int Comment = 10_000;
    public const int StatusReason = 1_000;
    public const int SavedViewName = 200;
    public const int SavedViewFilters = 10_000;
}
