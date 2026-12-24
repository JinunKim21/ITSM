using System.Net;
using System.Text;
using System.Text.Json;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Validation;

/// <summary>잘못된 입력은 500이 아니라 화면이 토스트로 띄울 수 있는 400 { message }로 답한다(실제 HTTP 파이프라인).</summary>
[Collection(SqlServerCollection.Name)]
public class InputValidationTests : IDisposable
{
    private readonly SqlServerTestDatabase _db;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public InputValidationTests(SqlServerTestDatabase db)
    {
        _db = db;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:DefaultConnection", db.ConnectionString);
            b.UseSetting("DevAuth:Enabled", "true");
            b.UseSetting("DevAuth:UserEmail", "jinun.kim@vatechewoo.com");
            // 생성에 성공하는 테스트가 실제 메일을 보내지 않게
            b.UseSetting("Notifications:Email:Enabled", "false");
        });
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static string X(int length) => new('가', length);

    private async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpMethod method, string url, object body)
    {
        var json = body as string ?? JsonSerializer.Serialize(body);
        var res = await _client.SendAsync(new HttpRequestMessage(method, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
        return (res.StatusCode, await res.Content.ReadAsStringAsync());
    }

    private async Task AssertRejectedAsync(HttpMethod method, string url, object body, string expectedInMessage)
    {
        var (status, text) = await SendAsync(method, url, body);
        Assert.True(status == HttpStatusCode.BadRequest, $"{status}: {text[..Math.Min(text.Length, 500)]}");
        Assert.Contains(expectedInMessage, JsonDocument.Parse(text).RootElement.GetProperty("message").GetString());
    }

    private async Task<Dictionary<string, object?>> NewTicketAsync()
    {
        await using var db = _db.CreateContext();
        return new()
        {
            ["title"] = "제목",
            ["description"] = "내용",
            ["requesterId"] = await db.Users.Select(u => u.Id).FirstAsync(),
            ["systemId"] = await db.TicketSystems.Where(s => s.IsActive).Select(s => s.Id).FirstAsync(),
            ["categoryId"] = await db.TicketCategories.Where(c => c.IsActive).Select(c => c.Id).FirstAsync(),
        };
    }

    [Fact]
    public async Task 새_티켓_제목과_내용은_제한까지만_받는다()
    {
        var body = await NewTicketAsync();
        body["title"] = X(InputLimits.Title);
        body["description"] = X(InputLimits.Description);
        var (status, text) = await SendAsync(HttpMethod.Post, "/api/tickets", body);
        Assert.True(status == HttpStatusCode.Created, text[..Math.Min(text.Length, 500)]);

        body["title"] = X(InputLimits.Title + 1);
        await AssertRejectedAsync(HttpMethod.Post, "/api/tickets", body, "제목은 300자");
        body["title"] = "제목";
        body["description"] = X(InputLimits.Description + 1);
        await AssertRejectedAsync(HttpMethod.Post, "/api/tickets", body, "요청 내용은 20,000자");
    }

    [Theory]
    [InlineData("assignees")]
    [InlineData("observers")]
    [InlineData("attachments")]
    public async Task 목록의_빈_값은_거부한다(string field)
    {
        var body = await NewTicketAsync();
        body[field] = new object?[] { null };
        await AssertRejectedAsync(HttpMethod.Post, "/api/tickets", body, "빈 값");

        if (field == "attachments") return; // 수정 API에는 첨부가 없다
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}", $$"""{"{{field}}":[null]}""", "빈 값");
    }

    [Fact]
    public async Task 티켓_수정도_길이를_검사한다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}", new { title = X(InputLimits.Title + 1) }, "제목은");
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}", new { description = X(InputLimits.Description + 1) }, "요청 내용은");
    }

    [Fact]
    public async Task 긴_재오픈_사유는_거부하고_상태는_그대로다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.Resolved, DateTime.UtcNow);
        var reason = X(InputLimits.StatusReason + 1);
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}/status", new { status = "Reopened", reason }, "사유는 1,000자");
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}", new { status = "Reopened", statusReason = reason }, "사유는 1,000자");

        await using var db = _db.CreateContext();
        Assert.Equal(TicketStatus.Resolved, (await db.Tickets.SingleAsync(t => t.Id == id)).Status);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("\"99\"")]
    [InlineData("\"Nope\"")]
    public async Task 없는_지연_사유는_거부하고_SLA를_멈추지_않는다(string value)
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var tail = $"\"updatePingPongReason\":true,\"pingPongReason\":{value}";
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}", $"{{{tail}}}", "pingPongReason");
        await AssertRejectedAsync(HttpMethod.Patch, $"/api/tickets/{id}/status", $"{{\"status\":\"InProgress\",{tail}}}", "pingPongReason");

        await using var db = _db.CreateContext();
        Assert.Null((await db.Tickets.SingleAsync(t => t.Id == id)).PingPongReason);
        Assert.False(await db.TicketStatusEvents.AnyAsync(e => e.TicketId == id));
    }

    [Fact]
    public async Task 긴_댓글은_거부한다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await AssertRejectedAsync(HttpMethod.Post, $"/api/tickets/{id}/comments", new { body = X(InputLimits.Comment + 1) }, "댓글은 10,000자");
    }

    [Fact]
    public async Task 저장된_뷰의_긴_이름과_조건은_거부한다()
    {
        await AssertRejectedAsync(HttpMethod.Post, "/api/saved-views",
            new { name = X(InputLimits.SavedViewName + 1), filtersJson = "{}" }, "뷰 이름은 200자");
        await AssertRejectedAsync(HttpMethod.Post, "/api/saved-views",
            new { name = "뷰", filtersJson = X(InputLimits.SavedViewFilters + 1) }, "FiltersJson");
    }
}
