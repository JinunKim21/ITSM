using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itsm.Api.Features.Board;
using Itsm.Api.Shared.Diagnostics;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Itsm.Api.Tests.Reliability;

/// <summary>상태 확인 주소, 예상 못 한 오류의 응답·파일 로그, 화면 오류 보고.</summary>
[Collection(SqlServerCollection.Name)]
public class DiagnosticsApiTests(SqlServerTestDatabase database) : IDisposable
{
    private readonly string _logDirectory = Path.Combine(Path.GetTempPath(), $"itsm-log-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory)) Directory.Delete(_logDirectory, recursive: true);
    }

    private WebApplicationFactory<Program> DevFactory() => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    {
        b.UseEnvironment("Development");
        b.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
        b.UseSetting("DevAuth:Enabled", "true");
        b.UseSetting("DevAuth:UserEmail", "jinun.kim@vatechewoo.com");
        b.UseSetting("FileLog:Enabled", "true");
        b.UseSetting("FileLog:Directory", _logDirectory);
        // 게시판 조회만 예상 못 한 예외가 나게 한다.
        b.ConfigureTestServices(s => s.AddScoped<IBoardService>(_ => throw new InvalidOperationException("내부 사정")));
    });

    private string ReadLog()
    {
        using var stream = new FileStream(Directory.GetFiles(_logDirectory, "itsm-*.log").Single(),
            FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return new StreamReader(stream).ReadToEnd();
    }

    [Theory]
    [InlineData("ko", "오류 번호")]
    [InlineData("en", "Error ID")]
    public async Task 예상_못_한_오류는_번호만_알려_주고_내용은_로그에_남긴다(string language, string expected)
    {
        await using var factory = DevFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", language);

        var res = await client.GetAsync("/api/tickets");

        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("내부 사정", text);
        var body = JsonSerializer.Deserialize<JsonElement>(text);
        var errorId = body.GetProperty("errorId").GetString()!;
        Assert.Contains($"{expected} {errorId}", body.GetProperty("message").GetString());

        var log = ReadLog();
        Assert.Contains(errorId, log);
        Assert.Contains("내부 사정", log);
        Assert.DoesNotContain("SELECT ", log); // 정상 SQL은 파일에 남기지 않는다
        Assert.DoesNotContain("[VRB]", log); // Logging:LogLevel을 따른다(Trace에는 요청 내용이 들어 있음)
        Assert.DoesNotContain("[DBG]", log);
    }

    [Fact]
    public async Task 사용자가_떠나_취소된_요청은_오류로_남기지_않는다()
    {
        var logger = new CountingLogger();
        var http = new DefaultHttpContext { RequestAborted = new CancellationToken(canceled: true) };

        var handled = await new UnexpectedErrorHandler(logger).TryHandleAsync(http, new Exception("취소됨"), http.RequestAborted);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status499ClientClosedRequest, http.Response.StatusCode);
        Assert.Equal(0, logger.Count);
    }

    private sealed class CountingLogger : ILogger<UnexpectedErrorHandler>
    {
        public int Count { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f) => Count++;
    }

    [Fact]
    public async Task 화면_오류를_로그에_남기고_가짜_로그_줄은_만들지_못한다()
    {
        await using var factory = DevFactory();
        using var client = factory.CreateClient();

        var res = await client.PostAsJsonAsync("/api/client-errors", new
        {
            errorId = "ABCD1234",
            message = "TypeError: x\n2026-01-01 00:00:00.000 +09:00 [INF] 가짜 줄",
            stack = new string('s', 10_000),
            path = "/tickets/1",
        });

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        var log = ReadLog();
        Assert.Contains("ABCD1234", log);
        Assert.Contains("/tickets/1", log);
        Assert.DoesNotContain("\n2026-01-01", log);
        Assert.DoesNotContain(new string('s', 4_001), log);
    }

    [Fact]
    public async Task DB가_정상이면_둘_다_200()
    {
        await using var factory = DevFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task 운영에서_DB가_안_되면_로그인_없이도_ready만_503이고_원인은_숨긴다()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("ConnectionStrings:DefaultConnection",
                "Server=(localdb)\\MSSQLLocalDB;Database=ItsmTests_DoesNotExist;Trusted_Connection=True;Connect Timeout=1;ConnectRetryCount=0");
        });
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());
        // 다른 API는 여전히 로그인 필수
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
    }
}
