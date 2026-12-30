using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Itsm.Api.Domain;
using Itsm.Api.Features.Board;
using Itsm.Api.Features.Export;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Tests.Export;

/// <summary>Excel/CSV 내보내기: 게시판과 같은 조건, 시간대 변환, CSV 이스케이프·수식 주입 방지.</summary>
[Collection(SqlServerCollection.Name)]
public class TicketExportTests : IDisposable
{
    private readonly SqlServerTestDatabase _db;
    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;

    public void Dispose() => CultureInfo.CurrentUICulture = _originalUiCulture;

    public TicketExportTests(SqlServerTestDatabase db)
    {
        _db = db;
        CultureInfo.CurrentUICulture = new CultureInfo("ko");
    }

    private async Task<Ticket> CreateTicketAsync(TicketStatus status, string title, DateTime? closedAt = null)
    {
        var id = await _db.CreateTicketAsync(status);
        await using var db = _db.CreateContext();
        var ticket = await db.Tickets.SingleAsync(t => t.Id == id);
        ticket.Title = title;
        ticket.ClosedAt = closedAt;
        if (closedAt is DateTime c) ticket.UpdatedAt = c;
        await db.SaveChangesAsync();
        return ticket;
    }

    private async Task<ExportFile> ExportAsync(TicketListQuery query, ExportFormat format, string? userTimeZone = "Asia/Seoul")
    {
        await using var db = _db.CreateContext();
        var service = new TicketExportService(
            new BoardService(db, new SlaCalculator(db)),
            Options.Create(new NotificationOptions { TimeZone = "Asia/Seoul" }));
        var exporter = new User { Name = "내보내는 사람", Email = "x@test", Department = "", TimeZone = userTimeZone };
        return await service.ExportAsync(query, format, exporter);
    }

    private static string CsvText(ExportFile file)
    {
        Assert.True(file.Content.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()), "CSV는 UTF-8 BOM으로 시작해야 Excel에서 한글이 안 깨진다");
        return Encoding.UTF8.GetString(file.Content, 3, file.Content.Length - 3);
    }

    [Fact]
    public async Task CSV는_따옴표_규칙과_수식_주입_방지를_지킨다()
    {
        var ticket = await CreateTicketAsync(TicketStatus.InProgress, "=HYPERLINK(\"x\"), 쉼표");

        var file = await ExportAsync(new TicketListQuery { Search = ticket.TicketNumber }, ExportFormat.Csv);
        var lines = CsvText(file).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
        Assert.EndsWith(".csv", file.FileName);
        Assert.StartsWith("번호,제목,상태,", lines[0]);
        Assert.Equal(2, lines.Length);
        // '를 붙여 수식으로 실행되지 않게 하고, 쉼표·따옴표가 있으니 전체를 따옴표로 감싸고 "는 두 번
        Assert.Contains($"{ticket.TicketNumber},\"'=HYPERLINK(\"\"x\"\"), 쉼표\",처리중,", lines[1]);
    }

    [Theory]
    [InlineData("평범한 제목", "평범한 제목")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM", "'@SUM")]
    [InlineData("줄\n바꿈", "\"줄\n바꿈\"")]
    [InlineData(null, "")]
    public void CSV_이스케이프(string? value, string expected) =>
        Assert.Equal(expected, CsvExportWriter.Escape(value));

    [Fact]
    public async Task Excel은_머리글과_사용자_시간대_시각을_쓴다()
    {
        var ticket = await CreateTicketAsync(TicketStatus.InProgress, "엑셀 테스트");

        var file = await ExportAsync(new TicketListQuery { Search = ticket.TicketNumber }, ExportFormat.Xlsx, "Asia/Seoul");

        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        var sheet = workbook.Worksheet(1);
        Assert.Equal("번호", sheet.Cell(1, 1).GetString());
        Assert.Equal("생성 시각 (GMT+9)", sheet.Cell(1, 12).GetString());
        Assert.Equal(ticket.TicketNumber, sheet.Cell(2, 1).GetString());
        Assert.Equal("엑셀 테스트", sheet.Cell(2, 2).GetString());
        Assert.Equal("처리중", sheet.Cell(2, 3).GetString());
        // 생성 시각은 UTC + 9시간 (초 이하는 DB 저장 정밀도 차이가 있을 수 있어 분까지만 비교)
        var created = sheet.Cell(2, 12).GetDateTime();
        Assert.Equal(ticket.CreatedAt.AddHours(9).ToString("yyyy-MM-dd HH:mm"), created.ToString("yyyy-MM-dd HH:mm"));
        Assert.True(sheet.Cell(3, 1).IsEmpty());
    }

    [Theory]
    [InlineData("(주)바텍")]
    [InlineData("")] // 모르면 빈 칸
    public async Task 요청자_회사가_상세와_Excel에_나온다(string company)
    {
        var ticket = await CreateTicketAsync(TicketStatus.InProgress, "회사 표시");
        await using var db = _db.CreateContext();
        var requester = new User { Name = "요청한 사람", Email = $"{Guid.NewGuid():N}@example.com", Department = "", Company = company };
        (await db.Tickets.SingleAsync(t => t.Id == ticket.Id)).Requester = requester;
        await db.SaveChangesAsync();

        var file = await ExportAsync(new TicketListQuery { Search = ticket.TicketNumber }, ExportFormat.Xlsx);
        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        Assert.Equal("요청자 회사", workbook.Worksheet(1).Cell(1, 8).GetString());
        Assert.Equal(company, workbook.Worksheet(1).Cell(2, 8).GetString());

        var detail = await new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, requester.Id)).GetTicketDetailAsync(ticket.Id);
        Assert.Equal(company, detail!.RequesterCompany);
    }

    [Fact]
    public async Task 영어_요청이면_영어_머리글과_상태()
    {
        var ticket = await CreateTicketAsync(TicketStatus.InProgress, "english");
        CultureInfo.CurrentUICulture = new CultureInfo("en");

        var file = await ExportAsync(new TicketListQuery { Search = ticket.TicketNumber }, ExportFormat.Csv, "America/New_York");
        var lines = CsvText(file).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Ticket #,Title,Status,", lines[0]);
        Assert.Contains("Created (GMT-", lines[0]);
        Assert.Contains(",In progress,", lines[1]);
    }

    [Fact]
    public async Task 게시판처럼_오래된_종료_티켓은_빼고_선택한_티켓_내보내기는_포함한다()
    {
        var now = DateTime.UtcNow;
        var old = await CreateTicketAsync(TicketStatus.Closed, "오래된 종료", now.AddDays(-30));
        var open = await CreateTicketAsync(TicketStatus.InProgress, "진행중");

        // 게시판 기본 조건(상태 필터 종료) — 7일 지난 종료 티켓은 빠진다
        var byFilter = CsvText(await ExportAsync(new TicketListQuery { Status = [TicketStatus.Closed] }, ExportFormat.Csv));
        Assert.DoesNotContain(old.TicketNumber, byFilter);

        // 선택한 티켓(ids)은 종료 7일 규칙과 무관하게 그 티켓들만
        var byIds = CsvText(await ExportAsync(new TicketListQuery { Ids = [old.Id, open.Id], IncludeAllClosed = true }, ExportFormat.Csv));
        var lines = byIds.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Contains(old.TicketNumber, byIds);
        Assert.Contains(open.TicketNumber, byIds);
    }
}
