using System.Net;
using System.Text.Json.Serialization;
using Microsoft.Identity.Client;

namespace Itsm.Api.Features.Users;

/// <summary>회사 디렉터리(Entra ID)의 사용자 한 명.</summary>
/// <param name="ObjectId">Entra 개체 ID(oid) — DB <c>User.EntraObjectId</c>와 맞춘다.</param>
/// <param name="Email">메일 주소. 메일이 없는 계정은 UPN.</param>
public record DirectoryUser(string ObjectId, string Name, string Email, string Department, string Company, string? JobTitle);

/// <summary>디렉터리를 물을 수 없다(권한 없음·네트워크 오류 등).</summary>
public class DirectoryUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>사용자를 어디서 찾는가 — 운영은 Microsoft Graph, 테스트는 가짜.</summary>
public interface IUserDirectory
{
    /// <summary>물을 수 있게 설정돼 있는가. false면 검색은 DB에 이미 있는 사용자만.</summary>
    bool IsConfigured { get; }

    /// <summary>이름으로 찾는다(사용 중인 사내 계정만). 실패하면 DirectoryUnavailableException.</summary>
    Task<IReadOnlyList<DirectoryUser>> SearchAsync(string query, int top, CancellationToken ct);

    /// <summary>oid로 한 명. 없으면 null, 실패하면 DirectoryUnavailableException.</summary>
    Task<DirectoryUser?> GetAsync(string objectId, CancellationToken ct);
}

/// <summary>
/// Microsoft Graph로 회사 사용자를 찾는다. 앱 자신의 권한(<see cref="GraphAppClient"/>)으로 묻는다.
/// 필요 권한: Graph <b>애플리케이션</b> 권한 <c>User.Read.All</c> + 관리자 동의(부서·계정 사용 여부까지 읽어야 해서 User.ReadBasic.All로는 부족).
///
/// 검색은 <c>$search="displayName:..."</c> — 이름의 <b>단어 앞부분</b>이 맞으면 찾는다("김진" → 김진운, "Jin" → Jinwoon Kim).
/// 단어 중간("진운")으로는 찾지 못한다. 사용 중지된 계정·게스트는 뺀다.
/// </summary>
public sealed class GraphUserDirectory : IUserDirectory
{
    private const string Select = "id,displayName,mail,userPrincipalName,department,companyName,jobTitle";

    private readonly GraphAppClient _graph;
    private readonly ILogger<GraphUserDirectory> _logger;

    public GraphUserDirectory(GraphAppClient graph, ILogger<GraphUserDirectory> logger)
    {
        _graph = graph;
        _logger = logger;
    }

    public bool IsConfigured => _graph.IsConfigured;

    public async Task<IReadOnlyList<DirectoryUser>> SearchAsync(string query, int top, CancellationToken ct)
    {
        // $search 값 안의 큰따옴표·역슬래시는 구문을 깨므로 뺀다(이름에 들어갈 일 없음).
        var term = new string(query.Where(c => c != '"' && c != '\\').ToArray()).Trim();
        if (term.Length == 0) return [];

        var search = Uri.EscapeDataString($"\"displayName:{term}\"");
        var filter = Uri.EscapeDataString("accountEnabled eq true and userType eq 'Member'");
        var url = $"{GraphAppClient.GraphBase}/users?$search={search}&$filter={filter}&$select={Select}&$top={top}&$count=true";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        // $search·$count는 "고급 쿼리"라 이 헤더가 있어야 한다.
        request.Headers.Add("ConsistencyLevel", "eventual");

        var page = await SendAsync<GraphPage>(request, "검색", ct);
        return (page?.Value ?? [])
            .Select(ToDirectoryUser)
            .OfType<DirectoryUser>()
            .OrderBy(u => u.Name, StringComparer.CurrentCulture)
            .ToList();
    }

    public async Task<DirectoryUser?> GetAsync(string objectId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{GraphAppClient.GraphBase}/users/{Uri.EscapeDataString(objectId)}?$select={Select},accountEnabled");
        var user = await SendAsync<GraphUser>(request, "조회", ct);
        return user is { AccountEnabled: not false } ? ToDirectoryUser(user) : null;
    }

    /// <summary>보내고 JSON을 읽는다. 404면 default, 그 외 실패는 DirectoryUnavailableException.</summary>
    private async Task<T?> SendAsync<T>(HttpRequestMessage request, string what, CancellationToken ct)
    {
        try
        {
            using var response = await _graph.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return default;
            if (!response.IsSuccessStatusCode)
            {
                // 403이면 대개 User.Read.All(애플리케이션) 권한 또는 관리자 동의가 없는 것.
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Graph 사용자 {What} 실패 {Status}: {Body}", what, (int)response.StatusCode, body.Length > 500 ? body[..500] : body);
                throw new DirectoryUnavailableException($"Graph 사용자 {what} 실패 ({(int)response.StatusCode})");
            }
            return await response.Content.ReadFromJsonAsync<T>(ct);
        }
        catch (Exception ex) when (ex is MsalException or HttpRequestException or System.Text.Json.JsonException
                                   or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Graph 사용자 {What} 오류", what);
            throw new DirectoryUnavailableException($"Graph 사용자 {what} 오류", ex);
        }
    }

    private static DirectoryUser? ToDirectoryUser(GraphUser u)
    {
        var email = !string.IsNullOrWhiteSpace(u.Mail) ? u.Mail : u.UserPrincipalName;
        if (string.IsNullOrWhiteSpace(u.Id) || string.IsNullOrWhiteSpace(email)) return null;
        var name = string.IsNullOrWhiteSpace(u.DisplayName) ? email : u.DisplayName.Trim();
        return new DirectoryUser(u.Id, name, email.Trim(), u.Department?.Trim() ?? "", u.CompanyName?.Trim() ?? "", u.JobTitle?.Trim());
    }

    private sealed class GraphPage
    {
        [JsonPropertyName("value")] public List<GraphUser>? Value { get; set; }
    }

    private sealed class GraphUser
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("displayName")] public string? DisplayName { get; set; }
        [JsonPropertyName("mail")] public string? Mail { get; set; }
        [JsonPropertyName("userPrincipalName")] public string? UserPrincipalName { get; set; }
        [JsonPropertyName("department")] public string? Department { get; set; }
        [JsonPropertyName("companyName")] public string? CompanyName { get; set; }
        [JsonPropertyName("jobTitle")] public string? JobTitle { get; set; }
        [JsonPropertyName("accountEnabled")] public bool? AccountEnabled { get; set; }
    }
}
