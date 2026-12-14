namespace Itsm.Api.Features.Attachments;

/// <summary>
/// 첨부파일 내용을 두는 곳. 지금은 서버 로컬 폴더(LocalAttachmentStorage)만 있다.
/// Azure Blob으로 바꿀 때는 이 인터페이스의 구현을 하나 더 만들고 Program.cs 등록만 바꾸면 된다
/// (DB에는 키만 저장하므로 TicketAttachment/서비스/화면은 그대로).
/// </summary>
public interface IAttachmentStorage
{
    Task SaveAsync(string key, Stream content, CancellationToken ct = default);

    /// <summary>없으면 null.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);

    /// <summary>없어도 오류 아님.</summary>
    Task DeleteAsync(string key, CancellationToken ct = default);
}

/// <summary>
/// 서버 로컬 폴더 저장소. 설정 `Attachments:RootPath`(상대 경로면 ContentRoot 기준, 기본 App_Data/attachments).
/// 파일은 원래 이름이 아니라 서버가 만든 키("{ticketId}/{guid}", 확장자 없음)로 저장해서
/// 이름 충돌·경로 조작·폴더 안 실행 위험을 피한다.
/// 운영 서버가 여러 대가 되면 공유 폴더나 Blob으로 바꿔야 한다(서버마다 폴더가 따로라서).
/// </summary>
public class LocalAttachmentStorage : IAttachmentStorage
{
    private readonly string _root;

    public LocalAttachmentStorage(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
    }

    public string RootPath => _root;

    private string PathFor(string key)
    {
        var full = Path.GetFullPath(Path.Combine(_root, key));
        // 키는 서버가 만들지만, 혹시라도 루트 밖을 가리키면 거부한다.
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"잘못된 첨부파일 키입니다: {key}");
        return full;
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct = default)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, ct);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
