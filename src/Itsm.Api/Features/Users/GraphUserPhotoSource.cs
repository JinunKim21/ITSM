using System.Net;
using Microsoft.Identity.Client;

namespace Itsm.Api.Features.Users;

/// <summary>사용자 사진 한 장(작은 크기). ContentType은 image/* 만.</summary>
public record UserPhoto(byte[] Content, string ContentType);

public enum PhotoLookupStatus
{
    /// <summary>사진을 가져왔다.</summary>
    Found,
    /// <summary>사진이 없거나 그런 사용자가 없다 — 오래 기억해도 된다.</summary>
    NotFound,
    /// <summary>권한 없음·네트워크 오류 등 — 잠깐만 기억하고 다시 시도한다.</summary>
    Failed,
}

public record PhotoLookupResult(PhotoLookupStatus Status, UserPhoto? Photo = null);

/// <summary>사진을 어디서 가져오는가 — 운영은 Microsoft Graph, 테스트는 가짜.</summary>
public interface IUserPhotoSource
{
    /// <summary>가져올 수 있게 설정돼 있는가. false면 아무것도 묻지 않고 "사진 없음".</summary>
    bool IsConfigured { get; }

    /// <param name="userKey">Entra 개체 ID(oid) 또는 UPN(로그인 이메일).</param>
    Task<PhotoLookupResult> GetAsync(string userKey, CancellationToken ct);
}

/// <summary>
/// Microsoft Graph에서 사용자 프로필 사진을 가져온다. 로그인한 사람의 토큰이 아니라 앱 자신의 권한(<see cref="GraphAppClient"/>)으로 묻는다 —
/// 다른 사람(한 번도 로그인하지 않은 요청자 포함) 사진도 보여야 하고, 개발용 인증(DevAuth)으로 띄워도 동작하게.
/// 필요 권한: Graph <b>애플리케이션</b> 권한 <c>ProfilePhoto.Read.All</c>(또는 <c>User.Read.All</c>) + 관리자 동의.
/// 설정이 없으면 IsConfigured=false → 화면은 지금처럼 이름 첫 글자.
/// </summary>
public sealed class GraphUserPhotoSource : IUserPhotoSource
{
    // 아바타는 최대 32px라 96x96이면 충분하다(원본은 수백 KB일 수 있음). 원본이 작아 96x96이 없으면 기본 사진으로.
    private static readonly string[] PhotoPaths = ["photos/96x96/$value", "photo/$value"];

    private readonly GraphAppClient _graph;
    private readonly ILogger<GraphUserPhotoSource> _logger;

    public GraphUserPhotoSource(GraphAppClient graph, ILogger<GraphUserPhotoSource> logger)
    {
        _graph = graph;
        _logger = logger;
    }

    public bool IsConfigured => _graph.IsConfigured;

    public async Task<PhotoLookupResult> GetAsync(string userKey, CancellationToken ct)
    {
        if (!_graph.IsConfigured) return new(PhotoLookupStatus.NotFound);

        try
        {
            foreach (var path in PhotoPaths)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{GraphAppClient.GraphBase}/users/{Uri.EscapeDataString(userKey)}/{path}");
                using var response = await _graph.SendAsync(request, ct);

                if (response.StatusCode == HttpStatusCode.NotFound)
                    continue; // 이 크기가 없거나, 사진·사용자가 없음

                if (!response.IsSuccessStatusCode)
                {
                    // 403이면 대개 ProfilePhoto.Read.All 권한 또는 관리자 동의가 없는 것.
                    _logger.LogWarning("Graph 사진 조회 실패 {Status} ({UserKey})", (int)response.StatusCode, userKey);
                    return new(PhotoLookupStatus.Failed);
                }

                var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
                if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return new(PhotoLookupStatus.Failed);

                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                return bytes.Length == 0
                    ? new(PhotoLookupStatus.NotFound)
                    : new(PhotoLookupStatus.Found, new UserPhoto(bytes, contentType));
            }

            return new(PhotoLookupStatus.NotFound);
        }
        catch (Exception ex) when (ex is MsalException or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Graph 사진 조회 오류 ({UserKey})", userKey);
            return new(PhotoLookupStatus.Failed);
        }
    }
}
