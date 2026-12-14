using Itsm.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Admin;

/// <summary>
/// 첫 관리자 지정. 관리자가 한 명도 없을 때만 설정 Admin:BootstrapEmails에 적힌 이메일의 사용자를 관리자로 만든다.
/// 관리자가 이미 있으면 아무것도 하지 않으므로, 관리자 페이지에서 해제한 사람이 재시작으로 되살아나지 않는다.
/// 이후 관리자 추가/해제는 관리자 페이지에서 한다.
/// </summary>
public static class AdminBootstrap
{
    public const string ConfigKey = "Admin:BootstrapEmails";

    /// <returns>이번에 관리자로 지정한 사용자 수.</returns>
    public static async Task<int> EnsureAdminAsync(AppDbContext db, IEnumerable<string> bootstrapEmails, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.IsAdmin, ct)) return 0;

        var emails = bootstrapEmails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .ToList();
        if (emails.Count == 0) return 0;

        var users = await db.Users.Where(u => emails.Contains(u.Email)).ToListAsync(ct);
        foreach (var user in users) user.IsAdmin = true;
        await db.SaveChangesAsync(ct);
        return users.Count;
    }

    /// <summary>Program.cs 기동 시 호출. DB가 아직 마이그레이션되지 않았어도 앱 기동은 막지 않고 경고만 남긴다.</summary>
    public static async Task RunAtStartupAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminBootstrap));
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var emails = config.GetSection(ConfigKey).Get<string[]>() ?? [];

        try
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var promoted = await EnsureAdminAsync(db, emails);
            if (promoted > 0)
                logger.LogInformation("관리자가 없어 {ConfigKey}의 사용자 {Count}명을 관리자로 지정했습니다.", ConfigKey, promoted);
            else if (!await db.Users.AnyAsync(u => u.IsAdmin))
                logger.LogWarning("관리자가 한 명도 없습니다. {ConfigKey}에 기존 사용자의 이메일을 넣고 재시작하세요.", ConfigKey);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "첫 관리자 지정을 건너뜁니다(DB 마이그레이션이 적용되지 않았을 수 있음).");
        }
    }
}
