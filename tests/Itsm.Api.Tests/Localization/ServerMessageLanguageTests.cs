using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itsm.Api.Shared.Localization;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Itsm.Api.Tests.Localization;

/// <summary>
/// 다국어 2단계: 서버가 만드는 문구(오류 메시지·관리자 설정 이름)가 Accept-Language를 따른다.
/// 실제 HTTP 파이프라인(UseRequestLocalization → 컨트롤러 → 서비스)을 테스트 DB에 붙여 검증한다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class ServerMessageLanguageTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ServerMessageLanguageTests(SqlServerTestDatabase db)
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:DefaultConnection", db.ConnectionString);
            // 개발 PC에서 Entra를 시험하느라 appsettings.Development.json의 DevAuth를 꺼도 테스트는 개발용 인증으로 뜨게.
            b.UseSetting("DevAuth:Enabled", "true");
            b.UseSetting("DevAuth:UserEmail", "jinun.kim@vatechewoo.com");
        });
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private Task<(HttpStatusCode Status, JsonElement Body)> GetAsync(string url, string? acceptLanguage) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, url), acceptLanguage);

    private async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(HttpRequestMessage req, string? acceptLanguage)
    {
        if (acceptLanguage != null) req.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        var res = await _client.SendAsync(req);
        return (res.StatusCode, await res.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Theory]
    [InlineData("en", "Ticket not found.")]
    [InlineData("en-US,en;q=0.9", "Ticket not found.")]
    [InlineData("ko", "티켓을 찾을 수 없습니다.")]
    [InlineData(null, "티켓을 찾을 수 없습니다.")]  // 헤더 없음 → 한국어
    [InlineData("fr", "티켓을 찾을 수 없습니다.")]  // 지원하지 않는 언어 → 한국어
    public async Task 오류_메시지는_요청_언어를_따른다(string? acceptLanguage, string expected)
    {
        // 없는 티켓에 댓글 등록 → 404 { message } (서비스가 만든 오류 메시지)
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/tickets/999999/comments")
        {
            Content = JsonContent.Create(new { body = "hello" })
        };
        var (status, body) = await SendAsync(req, acceptLanguage);

        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal(expected, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task 관리자_설정_이름도_요청_언어를_따른다()
    {
        var (enStatus, en) = await GetAsync("/api/admin/settings", "en");
        var (_, ko) = await GetAsync("/api/admin/settings", "ko");

        Assert.Equal(HttpStatusCode.OK, enStatus);
        Assert.Equal("Auto-close check interval", Label(en, "AutoClose.IntervalMinutes"));
        Assert.Equal("자동 종료 확인 주기", Label(ko, "AutoClose.IntervalMinutes"));

        static string? Label(JsonElement list, string key) =>
            list.EnumerateArray().Single(s => s.GetProperty("key").GetString() == key).GetProperty("label").GetString();
    }

    [Fact]
    public void LocalizedText는_현재_UI_언어를_따른다()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            Assert.Equal("Ticket not found.", Messages.TicketNotFound);
            CultureInfo.CurrentUICulture = new CultureInfo("ko-KR");
            Assert.Equal("티켓을 찾을 수 없습니다.", Messages.TicketNotFound);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
