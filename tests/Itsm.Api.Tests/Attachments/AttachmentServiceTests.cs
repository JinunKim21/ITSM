using System.Text;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Admin;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Itsm.Api.Tests.Attachments;

/// <summary>첨부파일 올리기·내려받기·삭제(권한). 저장소는 테스트마다 임시 폴더.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class AttachmentServiceTests : IDisposable
{
    private readonly SqlServerTestDatabase _db;
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"itsm-attach-{Guid.NewGuid():N}");
    private readonly LocalAttachmentStorage _storage;

    public AttachmentServiceTests(SqlServerTestDatabase db)
    {
        _db = db;
        _storage = new LocalAttachmentStorage(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private AttachmentService Service(AppDbContext db, int? viewer) =>
        new(db, _storage, new AppSettings(db),
            new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, viewer)),
            NullLogger<AttachmentService>.Instance);

    private static AttachmentUpload Text(string name, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return new AttachmentUpload(name, bytes.Length, () => new MemoryStream(bytes));
    }

    private async Task<List<int>> UserIdsAsync()
    {
        await using var db = _db.CreateContext();
        return await db.Users.Where(u => !u.IsAdmin).OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
    }

    private int FilesOnDisk() => Directory.Exists(_root) ? Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length : 0;

    private async Task<TicketDetailDto> UploadOkAsync(int ticketId, int uploader, params AttachmentUpload[] files)
    {
        await using var db = _db.CreateContext();
        var result = await Service(db, uploader).UploadAsync(ticketId, uploader, files);
        Assert.True(result.Succeeded, result.Error);
        return result.Value!;
    }

    [Fact]
    public async Task 올린_파일은_상세에_나오고_같은_내용으로_내려받는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);

        var detail = await UploadOkAsync(ticketId, u[0], Text(@"C:\fakepath\로그.txt", "hello"), Text("b.png", "png"));

        Assert.Equal(["로그.txt", "b.png"], detail.Attachments.Select(a => a.FileName));
        var log = detail.Attachments[0];
        Assert.Equal("text/plain", log.ContentType);
        Assert.Equal(5, log.SizeBytes);
        Assert.Equal(u[0], log.UploadedById);
        Assert.True(log.CanDelete); // 올린 사람
        Assert.Equal(2, FilesOnDisk());

        await using var db = _db.CreateContext();
        var file = await Service(db, u[1]).OpenAsync(ticketId, log.Id);
        Assert.NotNull(file);
        await using (file.Content)
        {
            using var reader = new StreamReader(file.Content);
            Assert.Equal("hello", await reader.ReadToEndAsync());
        }

        // 다른 티켓 id로는 찾지 못한다
        Assert.Null(await Service(db, u[1]).OpenAsync(ticketId + 100000, log.Id));
    }

    [Fact]
    public async Task 첨부는_티켓_버전을_바꾸지_않는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        byte[] before;
        await using (var db = _db.CreateContext())
            before = (await db.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId)).RowVersion;

        await UploadOkAsync(ticketId, u[0], Text("a.txt", "a"));

        await using var verify = _db.CreateContext();
        Assert.Equal(before, (await verify.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId)).RowVersion);
    }

    [Fact]
    public async Task 크기_초과나_실행_파일이_하나라도_있으면_아무것도_올리지_않는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using var db = _db.CreateContext();
        var service = Service(db, u[0]);

        var tooBig = new AttachmentUpload("big.zip", 21L * 1024 * 1024, () => throw new InvalidOperationException("읽으면 안 됨"));
        var r1 = await service.UploadAsync(ticketId, u[0], [Text("ok.txt", "ok"), tooBig]);
        Assert.False(r1.Succeeded);
        Assert.Contains("20MB", r1.Error);

        var r2 = await service.UploadAsync(ticketId, u[0], [Text("ok.txt", "ok"), Text("run.PS1", "x")]);
        Assert.False(r2.Succeeded);

        var r3 = await service.UploadAsync(ticketId, u[0], [Text("empty.txt", "")]);
        Assert.False(r3.Succeeded);

        Assert.Equal(0, FilesOnDisk());
        Assert.False(await db.TicketAttachments.AnyAsync(a => a.TicketId == ticketId));
    }

    [Fact]
    public async Task 관련_없는_사람은_삭제할_수_없고_올린_사람_담당자_관리자는_삭제한다()
    {
        var u = await UserIdsAsync();
        var (uploader, assignee, stranger) = (u[0], u[1], u[2]);
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using (var setup = _db.CreateContext())
        {
            setup.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = assignee, IsPrimary = true, AssignedAt = DateTime.UtcNow });
            await setup.SaveChangesAsync();
        }

        var detail = await UploadOkAsync(ticketId, uploader, Text("1.txt", "1"), Text("2.txt", "2"), Text("3.txt", "3"));
        var ids = detail.Attachments.Select(a => a.Id).ToList();

        await using var db = _db.CreateContext();
        User Load(int id) => db.Users.Single(x => x.Id == id);

        // 관련 없는 사람: 403, 상세에서도 삭제 버튼 없음
        var denied = await Service(db, stranger).DeleteAsync(ticketId, ids[0], Load(stranger));
        Assert.Equal(ServiceErrorType.Forbidden, denied.ErrorType);
        var strangerView = await new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, stranger)).GetTicketDetailAsync(ticketId);
        Assert.All(strangerView!.Attachments, a => Assert.False(a.CanDelete));

        // 올린 사람
        var r1 = await Service(db, uploader).DeleteAsync(ticketId, ids[0], Load(uploader));
        Assert.True(r1.Succeeded, r1.Error);

        // 담당자(남이 올린 파일)
        var r2 = await Service(db, assignee).DeleteAsync(ticketId, ids[1], Load(assignee));
        Assert.True(r2.Succeeded, r2.Error);

        // 관리자 (티켓과 무관해도)
        // 추적되지 않는 사본으로 이 요청에서만 관리자 취급(DB의 관리자 여부는 바꾸지 않음 — 다른 테스트와 DB를 공유하므로)
        var admin = new User { Id = stranger, Name = "관리자", Email = "admin@test", IsAdmin = true };
        var r3 = await Service(db, stranger).DeleteAsync(ticketId, ids[2], admin);
        Assert.True(r3.Succeeded, r3.Error);
        Assert.Empty(r3.Value!.Attachments);

        Assert.Equal(0, FilesOnDisk());
    }
}
