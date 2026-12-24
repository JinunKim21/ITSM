using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Itsm.Api.Tests.Auth;

/// <summary>
/// 개발용 인증(DevAuth)은 모든 요청을 한 사용자로 로그인시키므로 Development 환경에서만 켜질 수 있어야 한다.
/// 운영 환경에서 설정 실수로 켜지면 앱이 기동되지 않아야 한다(조용히 무시하지 않음).
/// 검사는 DB에 닿기 전(서비스 등록 단계)에 일어나므로 테스트 DB가 필요 없다.
/// </summary>
public class DevAuthEnvironmentGuardTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Development가_아닌_환경에서_DevAuth를_켜면_기동하지_않는다(string environment)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment(environment);
            b.UseSetting("DevAuth:Enabled", "true");
        });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("DevAuth", Flatten(ex));
    }

    private static string Flatten(Exception ex)
    {
        var messages = new List<string>();
        for (Exception? e = ex; e != null; e = e.InnerException) messages.Add(e.Message);
        return string.Join(" | ", messages);
    }
}
