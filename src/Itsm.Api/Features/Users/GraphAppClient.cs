using System.Net.Http.Headers;
using Microsoft.Identity.Client;

namespace Itsm.Api.Features.Users;

/// <summary>
/// Microsoft Graph를 <b>앱 자신의 권한</b>(클라이언트 자격 증명)으로 부르는 공용 클라이언트 — 사진(GraphUserPhotoSource)과
/// 사용자 검색(GraphUserDirectory)이 함께 쓴다. 로그인한 사람의 토큰이 아니어서 개발용 인증(DevAuth)으로 띄워도 동작한다.
///
/// 필요: AzureAd:TenantId / ClientId / ClientSecret (로그인과 같은 앱 등록) + 쓰는 기능별 Graph <b>애플리케이션</b> 권한과 관리자 동의
/// (사진 <c>ProfilePhoto.Read.All</c>, 사용자 검색 <c>User.Read.All</c> — User.Read.All이 있으면 사진도 된다).
/// 셋 중 하나라도 없으면 IsConfigured=false.
/// </summary>
public sealed class GraphAppClient
{
    public const string GraphBase = "https://graph.microsoft.com/v1.0";
    private static readonly string[] Scopes = ["https://graph.microsoft.com/.default"];

    private readonly IHttpClientFactory _httpFactory;
    // 싱글톤으로 두어 MSAL이 앱 토큰(약 1시간)을 재사용하게 한다.
    private readonly IConfidentialClientApplication? _app;

    public GraphAppClient(IConfiguration configuration, IHttpClientFactory httpFactory)
    {
        _httpFactory = httpFactory;

        var azureAd = configuration.GetSection("AzureAd");
        var tenantId = azureAd["TenantId"];
        var clientId = azureAd["ClientId"];
        var clientSecret = azureAd["ClientSecret"];
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            return;

        var instance = (azureAd["Instance"] ?? "https://login.microsoftonline.com/").TrimEnd('/');
        _app = ConfidentialClientApplicationBuilder.Create(clientId)
            .WithClientSecret(clientSecret)
            .WithAuthority($"{instance}/{tenantId}")
            .Build();
    }

    public bool IsConfigured => _app != null;

    /// <summary>앱 토큰을 붙여 보낸다. 설정이 없으면 InvalidOperationException. 토큰 오류는 MsalException.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (_app == null) throw new InvalidOperationException("Graph(AzureAd) 설정이 없습니다.");

        var token = await _app.AcquireTokenForClient(Scopes).ExecuteAsync(ct);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return await _httpFactory.CreateClient(nameof(GraphAppClient)).SendAsync(request, ct);
    }
}
