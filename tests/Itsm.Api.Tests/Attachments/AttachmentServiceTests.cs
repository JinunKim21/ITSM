using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Attachments;

/// <summary>첨부 링크 추가(주소 검사·이름 찾기)와 삭제(권한).</summary>
[Collection(SqlServerCollection.Name)]
public sealed class AttachmentServiceTests
{
    private readonly SqlServerTestDatabase _db;

    public AttachmentServiceTests(SqlServerTestDatabase db) => _db = db;

    private static TicketService Tickets(AppDbContext db, int? viewer) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, viewer));

    private static AttachmentService Service(AppDbContext db, int? viewer) => new(db, Tickets(db, viewer));

    private async Task<List<int>> UserIdsAsync()
    {
        await using var db = _db.CreateContext();
        return await db.Users.Where(u => !u.IsAdmin).OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
    }

    private async Task<TicketDetailDto> AddOkAsync(int ticketId, int userId, string url, string? name = null)
    {
        await using var db = _db.CreateContext();
        var result = await Service(db, userId).AddAsync(ticketId, userId, new AddAttachmentRequest { Url = url, Name = name });
        Assert.True(result.Succeeded, result.Error);
        return result.Value!;
    }

    [Fact]
    public async Task 추가한_링크는_상세에_나오고_티켓_버전은_바뀌지_않는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        byte[] before;
        await using (var db = _db.CreateContext())
            before = (await db.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId)).RowVersion;

        await AddOkAsync(ticketId, u[0], "  https://contoso.sharepoint.com/:x:/s/it/Eabc?e=1  ", " 정산표 ");
        var detail = await AddOkAsync(ticketId, u[0], "https://contoso.sharepoint.com/sites/it/Docs/a.xlsx");

        Assert.Equal(["정산표", "a.xlsx"], detail.Attachments.Select(a => a.Name));
        var first = detail.Attachments[0];
        Assert.Equal("https://contoso.sharepoint.com/:x:/s/it/Eabc?e=1", first.Url);
        Assert.Equal(u[0], first.AddedById);
        Assert.True(first.CanDelete); // 추가한 사람

        await using var verify = _db.CreateContext();
        Assert.Equal(before, (await verify.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId)).RowVersion);
    }

    [Theory]
    [InlineData("https://c.sharepoint.com/:x:/r/sites/it/_layouts/15/Doc.aspx?sourcedoc=%7B1%7D&file=%EC%A0%95%EC%82%B0.xlsx&action=default", "정산.xlsx")]
    [InlineData("https://c.sharepoint.com/sites/it/Shared%20Documents/%ED%9D%90%EB%A6%84%EB%8F%84%20v2.pptx?web=1", "흐름도 v2.pptx")]
    [InlineData("https://c.sharepoint.com/sites/it/Docs/Forms/AllItems.aspx?id=%2Fsites%2Fit%2FDocs%2F2026%20%EC%9E%90%EB%A3%8C&viewid=1", "2026 자료")]
    [InlineData("https://c.sharepoint.com/:x:/s/it/EabcDEF?e=1", "c.sharepoint.com")]
    [InlineData("https://c.sharepoint.com/sites/it/SitePages/Home.aspx", "c.sharepoint.com")]
    public void 이름을_비우면_주소에서_찾는다(string url, string expected)
    {
        Assert.True(AttachmentRules.TryParseUrl(url, out var uri));
        Assert.Equal(expected, AttachmentRules.NameFromUrl(uri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("a.xlsx")]
    [InlineData("/sites/it/a.xlsx")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/a.xlsx")]
    [InlineData(@"\\server\share\a.xlsx")]
    [InlineData("https://contoso.sharepoint.com@evil.example/a.xlsx")]
    public async Task 웹_링크가_아니면_거부한다(string? url)
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using var db = _db.CreateContext();

        var result = await Service(db, u[0]).AddAsync(ticketId, u[0], new AddAttachmentRequest { Url = url });

        Assert.Equal(ServiceErrorType.BadRequest, result.ErrorType);
        Assert.False(await db.TicketAttachments.AnyAsync(a => a.TicketId == ticketId));
    }

    [Fact]
    public async Task 너무_긴_링크는_거부한다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using var db = _db.CreateContext();
        var result = await Service(db, u[0]).AddAsync(ticketId, u[0],
            new AddAttachmentRequest { Url = "https://a.example/" + new string('x', 2000) });
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task 티켓을_만들_때_링크를_함께_넣고_하나라도_틀리면_만들지_않는다()
    {
        var u = await UserIdsAsync();
        await using var db = _db.CreateContext();
        var title = $"링크 {Guid.NewGuid():N}";
        CreateTicketRequest Request(params string[] urls) => new()
        {
            Title = title,
            Description = "내용",
            RequesterId = u[1],
            SystemId = db.TicketSystems.First(s => s.IsActive).Id,
            CategoryId = db.TicketCategories.First(c => c.IsActive).Id,
            Attachments = urls.Select(x => new AddAttachmentRequest { Url = x }).ToList(),
        };

        var bad = await Tickets(db, u[0]).CreateTicketAsync(u[0], Request("https://a.example/1.txt", "javascript:alert(1)"));
        Assert.Equal(ServiceErrorType.BadRequest, bad.ErrorType);
        Assert.False(await db.Tickets.AnyAsync(t => t.Title == title));

        var ok = await Tickets(db, u[0]).CreateTicketAsync(u[0], Request("https://a.example/1.txt", "https://a.example/2.txt"));
        Assert.True(ok.Succeeded, ok.Error);
        Assert.Equal(["1.txt", "2.txt"], ok.Value!.Attachments.Select(a => a.Name));
        Assert.All(ok.Value.Attachments, a => Assert.Equal(u[0], a.AddedById)); // 요청자가 아니라 등록자
    }

    [Fact]
    public async Task 관련_없는_사람은_삭제할_수_없고_추가한_사람_담당자_관리자는_삭제한다()
    {
        var u = await UserIdsAsync();
        var (owner, assignee, stranger) = (u[0], u[1], u[2]);
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await using (var setup = _db.CreateContext())
        {
            setup.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = assignee, IsPrimary = true, AssignedAt = DateTime.UtcNow });
            await setup.SaveChangesAsync();
        }

        await AddOkAsync(ticketId, owner, "https://a.example/1.txt");
        await AddOkAsync(ticketId, owner, "https://a.example/2.txt");
        var detail = await AddOkAsync(ticketId, owner, "https://a.example/3.txt");
        var ids = detail.Attachments.Select(a => a.Id).ToList();

        await using var db = _db.CreateContext();
        User Load(int id) => db.Users.Single(x => x.Id == id);

        // 관련 없는 사람: 403, 상세에서도 삭제 버튼 없음
        var denied = await Service(db, stranger).DeleteAsync(ticketId, ids[0], Load(stranger));
        Assert.Equal(ServiceErrorType.Forbidden, denied.ErrorType);
        var strangerView = await Tickets(db, stranger).GetTicketDetailAsync(ticketId);
        Assert.All(strangerView!.Attachments, a => Assert.False(a.CanDelete));

        // 추가한 사람
        var r1 = await Service(db, owner).DeleteAsync(ticketId, ids[0], Load(owner));
        Assert.True(r1.Succeeded, r1.Error);

        // 담당자(남이 추가한 링크)
        var r2 = await Service(db, assignee).DeleteAsync(ticketId, ids[1], Load(assignee));
        Assert.True(r2.Succeeded, r2.Error);

        // 관리자 (티켓과 무관해도)
        // 추적되지 않는 사본으로 이 요청에서만 관리자 취급(DB의 관리자 여부는 바꾸지 않음 — 다른 테스트와 DB를 공유하므로)
        var admin = new User { Id = stranger, Name = "관리자", Email = "admin@test", IsAdmin = true };
        var r3 = await Service(db, stranger).DeleteAsync(ticketId, ids[2], admin);
        Assert.True(r3.Succeeded, r3.Error);
        Assert.Empty(r3.Value!.Attachments);
    }
}
