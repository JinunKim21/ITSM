using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Users;

/// <summary>
/// 사용자 검색 결과 한 줄. <see cref="UserId"/>가 있으면 이미 ITSM에 있는 사용자 — 그대로 고르면 된다.
/// 없으면 회사 디렉터리에만 있는 사람이라, 고를 때 <c>POST /api/users/directory/{entraObjectId}</c>로 ITSM 사용자로 만든 뒤 그 id를 쓴다.
/// </summary>
public class UserSearchItemDto
{
    public int? UserId { get; set; }
    public string? EntraObjectId { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = "";
    public string? JobTitle { get; set; }
}

/// <summary>ITSM 사용자(DB) 요약 — 고른 뒤 화면에 칩으로 보여 줄 만큼.</summary>
public class UserSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Department { get; set; } = "";

    public static UserSummaryDto From(User u) => new() { Id = u.Id, Name = u.Name, Email = u.Email, Department = u.Department };
}

public interface IUserDirectoryService
{
    /// <summary>요청자·담당자·참조자 고르기용 이름 검색. 디렉터리가 설정돼 있으면 회사 디렉터리, 아니면(또는 실패하면) ITSM에 이미 있는 사용자.</summary>
    Task<IReadOnlyList<UserSearchItemDto>> SearchAsync(string? query, CancellationToken ct);

    /// <summary>디렉터리 사용자를 ITSM 사용자로 만들거나(없으면) 찾아서 돌려준다. 이름·부서·회사는 디렉터리 값으로 맞춘다.</summary>
    Task<ServiceResult<UserSummaryDto>> EnsureFromDirectoryAsync(string entraObjectId, CancellationToken ct);
}

/// <summary>
/// 티켓에 사람을 지정하려면 DB에 <c>User</c> 행이 있어야 한다(FK). 그래서 검색은 디렉터리를 그대로 보여 주고,
/// 실제로 <b>고른 사람만</b> DB에 만든다(검색 결과 전원을 만들지 않음). 만들 때는 화면이 보낸 이름·이메일을 믿지 않고
/// 서버가 oid로 디렉터리를 다시 읽는다. 나중에 그 사람이 로그인하면 <c>CurrentUser</c>가 같은 oid로 이 행을 찾는다.
/// </summary>
public class UserDirectoryService : IUserDirectoryService
{
    internal const int MaxResults = 20;
    private const int MaxQueryLength = 100;

    private readonly AppDbContext _db;
    private readonly IUserDirectory _directory;
    private readonly ILogger<UserDirectoryService> _logger;

    public UserDirectoryService(AppDbContext db, IUserDirectory directory, ILogger<UserDirectoryService> logger)
    {
        _db = db;
        _directory = directory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<UserSearchItemDto>> SearchAsync(string? query, CancellationToken ct)
    {
        var q = query?.Trim() ?? "";
        if (q.Length == 0) return [];
        if (q.Length > MaxQueryLength) q = q[..MaxQueryLength];

        if (_directory.IsConfigured)
        {
            try
            {
                var found = await _directory.SearchAsync(q, MaxResults, ct);
                return await AttachUserIdsAsync(found, ct);
            }
            catch (DirectoryUnavailableException)
            {
                // 권한 누락·일시 오류 — 고를 수 있는 사람이 아예 없어지지 않게 ITSM에 있는 사용자로라도 찾는다(로그는 디렉터리 쪽에서 남김).
            }
        }

        return await SearchLocalAsync(q, ct);
    }

    /// <summary>디렉터리 결과 중 이미 ITSM에 있는 사람(oid 또는 이메일이 같음)에 UserId를 붙인다.</summary>
    private async Task<IReadOnlyList<UserSearchItemDto>> AttachUserIdsAsync(IReadOnlyList<DirectoryUser> found, CancellationToken ct)
    {
        var oids = found.Select(u => u.ObjectId).ToList();
        var emails = found.Select(u => u.Email).ToList();
        var known = await _db.Users.AsNoTracking()
            .Where(u => (u.EntraObjectId != null && oids.Contains(u.EntraObjectId)) || emails.Contains(u.Email))
            .Select(u => new { u.Id, u.EntraObjectId, u.Email })
            .ToListAsync(ct);

        return found.Select(d =>
        {
            var match = known.FirstOrDefault(k => k.EntraObjectId == d.ObjectId)
                ?? known.FirstOrDefault(k => string.Equals(k.Email, d.Email, StringComparison.OrdinalIgnoreCase));
            return new UserSearchItemDto
            {
                UserId = match?.Id,
                EntraObjectId = d.ObjectId,
                Name = d.Name,
                Email = d.Email,
                Department = d.Department,
                JobTitle = d.JobTitle,
            };
        }).ToList();
    }

    private async Task<IReadOnlyList<UserSearchItemDto>> SearchLocalAsync(string q, CancellationToken ct) =>
        await _db.Users.AsNoTracking()
            .Where(u => u.Name.Contains(q) || u.Email.Contains(q))
            .OrderBy(u => u.Name)
            .Take(MaxResults)
            .Select(u => new UserSearchItemDto
            {
                UserId = u.Id,
                EntraObjectId = u.EntraObjectId,
                Name = u.Name,
                Email = u.Email,
                Department = u.Department,
            })
            .ToListAsync(ct);

    public async Task<ServiceResult<UserSummaryDto>> EnsureFromDirectoryAsync(string entraObjectId, CancellationToken ct)
    {
        if (!Guid.TryParse(entraObjectId, out var parsed))
            return ServiceResult<UserSummaryDto>.Fail(Messages.InvalidDirectoryId);
        var oid = parsed.ToString(); // Entra oid는 소문자 하이픈 형식 — 로그인 클레임과 같게

        if (!_directory.IsConfigured)
        {
            // 디렉터리 없이도 이미 연결된 사용자라면 그대로 돌려준다.
            var existing = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.EntraObjectId == oid, ct);
            return existing != null
                ? ServiceResult<UserSummaryDto>.Success(UserSummaryDto.From(existing))
                : ServiceResult<UserSummaryDto>.Fail(Messages.DirectoryNotConfigured, ServiceErrorType.Unavailable);
        }

        DirectoryUser? d;
        try
        {
            d = await _directory.GetAsync(oid, ct);
        }
        catch (DirectoryUnavailableException)
        {
            return ServiceResult<UserSummaryDto>.Fail(Messages.DirectoryUnavailable, ServiceErrorType.Unavailable);
        }
        if (d == null) return ServiceResult<UserSummaryDto>.Fail(Messages.DirectoryUserNotFound, ServiceErrorType.NotFound);

        // 1) oid로 연결된 사용자 2) 같은 이메일의 기존 사용자(시드·이메일로만 등록된 사람)에 oid를 연결 3) 새로 만든다.
        var user = await _db.Users.FirstOrDefaultAsync(u => u.EntraObjectId == oid, ct)
            ?? await _db.Users.FirstOrDefaultAsync(u => u.Email == d.Email && u.EntraObjectId == null, ct);

        if (user == null)
        {
            user = new User { Name = d.Name, Email = d.Email, Department = d.Department, Company = d.Company, EntraObjectId = oid };
            _db.Users.Add(user);
        }
        else
        {
            user.EntraObjectId ??= oid;
            // 이름·부서·회사는 디렉터리를 따른다(JIT 로그인으로 생긴 사용자는 부서가 비어 있음). 이메일은 로그인 매칭에 쓰이므로 건드리지 않는다.
            if (!string.IsNullOrWhiteSpace(d.Name)) user.Name = d.Name;
            if (!string.IsNullOrWhiteSpace(d.Department)) user.Department = d.Department;
            if (!string.IsNullOrWhiteSpace(d.Company)) user.Company = d.Company;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // 같은 사람을 동시에 고른 다른 요청이 먼저 만들었거나, 이 이메일을 다른 oid의 사용자가 이미 쓰고 있다(이메일·oid 유니크).
            _logger.LogInformation(ex, "디렉터리 사용자 저장 충돌 ({Oid}) — 다시 조회", oid);
            _db.ChangeTracker.Clear();
            user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.EntraObjectId == oid || u.Email == d.Email, ct);
            if (user == null) throw;
        }

        return ServiceResult<UserSummaryDto>.Success(UserSummaryDto.From(user));
    }
}
