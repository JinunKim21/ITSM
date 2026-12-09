using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Itsm.Api.Domain;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Itsm.Api.Tests.Concurrency;

/// <summary>
/// 동시 수정 충돌 감지 2단계: 버전 노출(version/ETag) + If-Match 검사. 실제 HTTP 파이프라인
/// (헤더 해석 → 컨트롤러 → 서비스 → ConcurrencyConflictFilter)을 테스트 DB에 붙여 검증한다.
/// 개발용 인증(DevAuth)이 켜진 Development 환경으로 뜨므로 현재 사용자는 시드 사용자다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class TicketVersionApiTests : IDisposable
{
    private readonly SqlServerTestDatabase _db;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public TicketVersionApiTests(SqlServerTestDatabase db)
    {
        _db = db;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:DefaultConnection", db.ConnectionString);
        });
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<(JsonElement Body, string? ETag)> GetTicketAsync(int id)
    {
        var res = await _client.GetAsync($"/api/tickets/{id}");
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>(), res.Headers.ETag?.Tag);
    }

    private Task<HttpResponseMessage> PatchAsync(string url, object body, string? ifMatch)
    {
        var req = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) };
        if (ifMatch != null) req.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return _client.SendAsync(req);
    }

    private static string Quote(string version) => $"\"{version}\"";

    [Fact]
    public async Task 상세_조회는_version과_같은_값의_ETag를_준다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);

        var (body, etag) = await GetTicketAsync(id);

        var version = body.GetProperty("version").GetString();
        Assert.False(string.IsNullOrEmpty(version));
        Assert.Equal(Quote(version!), etag);
    }

    [Fact]
    public async Task 목록에도_version이_있다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var (detail, _) = await GetTicketAsync(id);

        var list = await _client.GetFromJsonAsync<JsonElement>("/api/tickets?pageSize=500");
        var item = list.GetProperty("groups").EnumerateArray()
            .SelectMany(g => g.GetProperty("items").EnumerateArray())
            .Single(i => i.GetProperty("id").GetInt32() == id);

        Assert.Equal(detail.GetProperty("version").GetString(), item.GetProperty("version").GetString());
    }

    [Fact]
    public async Task 현재_버전으로_수정하면_200이고_버전이_바뀐다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var (before, _) = await GetTicketAsync(id);
        var v1 = before.GetProperty("version").GetString()!;

        var res = await PatchAsync($"/api/tickets/{id}", new { title = "새 제목" }, Quote(v1));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var after = await res.Content.ReadFromJsonAsync<JsonElement>();
        var v2 = after.GetProperty("version").GetString()!;
        Assert.NotEqual(v1, v2);
        Assert.Equal(Quote(v2), res.Headers.ETag?.Tag);
        Assert.Equal("새 제목", after.GetProperty("title").GetString());
    }

    [Fact]
    public async Task 낡은_버전으로_수정하면_409와_최신_상세를_준다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var (seenByA, _) = await GetTicketAsync(id);
        var staleVersion = seenByA.GetProperty("version").GetString()!;

        // B가 먼저 우선순위를 바꾼다.
        var b = await PatchAsync($"/api/tickets/{id}", new { priority = "Urgent" }, Quote(staleVersion));
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);

        // A는 예전 화면 기준으로 제목을 고친다.
        var a = await PatchAsync($"/api/tickets/{id}", new { title = "A의 제목" }, Quote(staleVersion));

        Assert.Equal(HttpStatusCode.Conflict, a.StatusCode);
        var body = await a.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VersionConflict", body.GetProperty("code").GetString());
        var current = body.GetProperty("current");
        Assert.Equal("Urgent", current.GetProperty("priority").GetString());
        Assert.NotEqual("A의 제목", current.GetProperty("title").GetString());
        Assert.Equal(Quote(current.GetProperty("version").GetString()!), a.Headers.ETag?.Tag);

        var (latest, _) = await GetTicketAsync(id);
        Assert.Equal("동시성 테스트", latest.GetProperty("title").GetString()); // A의 변경은 저장되지 않음
    }

    [Fact]
    public async Task 낡은_버전의_상태_변경은_전이_규칙_오류보다_충돌로_먼저_안내한다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var (seenByA, _) = await GetTicketAsync(id);
        var staleVersion = seenByA.GetProperty("version").GetString()!;

        // B가 해결 처리한다.
        var b = await PatchAsync($"/api/tickets/{id}/status", new { status = "Resolved" }, Quote(staleVersion));
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);

        // A는 처리중이라고 보고 핑퐁 사유를 건다 — 지금 상태(Resolved)에서는 규칙상 400이지만, 낡은 화면이 원인이므로 409.
        var a = await PatchAsync($"/api/tickets/{id}/status",
            new { status = "InProgress", pingPongReason = "UserReply", updatePingPongReason = true }, Quote(staleVersion));

        Assert.Equal(HttpStatusCode.Conflict, a.StatusCode);
        var body = await a.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VersionConflict", body.GetProperty("code").GetString());
        Assert.Equal("Resolved", body.GetProperty("current").GetProperty("status").GetString());
    }

    [Fact]
    public async Task If_Match가_없으면_지금처럼_검사_없이_처리한다()
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await PatchAsync($"/api/tickets/{id}", new { priority = "Urgent" }, ifMatch: null);

        var res = await PatchAsync($"/api/tickets/{id}", new { title = "헤더 없이" }, ifMatch: null);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Theory]
    [InlineData("\"not-base64!\"")]
    [InlineData("\"AAAA\"")] // base64지만 8바이트가 아님
    [InlineData("\"AAAAAAAAB9E=\", \"AAAAAAAAB9F=\"")] // 값 여러 개
    public async Task If_Match_형식이_틀리면_400(string ifMatch)
    {
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);

        var res = await PatchAsync($"/api/tickets/{id}", new { title = "x" }, ifMatch);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
