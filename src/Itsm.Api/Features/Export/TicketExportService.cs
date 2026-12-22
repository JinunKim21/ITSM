using Itsm.Api.Domain;
using Itsm.Api.Features.Board;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Shared;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Features.Export;

public enum ExportFormat { Xlsx, Csv }

public sealed record ExportFile(byte[] Content, string ContentType, string FileName);

/// <summary>
/// 티켓 목록을 Excel/CSV 파일로. 대상·순서는 게시판과 같은 조건(<see cref="IBoardService.GetRowsAsync"/>)이고
/// 페이지·그룹 "더 보기" 제한 없이 조건에 맞는 전부를 내보낸다.
/// 시각은 내보내는 사람의 시간대(User.TimeZone, 모르면 Notifications:TimeZone)로 쓴다.
/// </summary>
public interface ITicketExportService
{
    Task<ExportFile> ExportAsync(TicketListQuery query, ExportFormat format, User? exporter, CancellationToken ct = default);
}

public class TicketExportService : ITicketExportService
{
    private readonly IBoardService _board;
    private readonly NotificationOptions _options;

    public TicketExportService(IBoardService board, IOptions<NotificationOptions> options)
    {
        _board = board;
        _options = options.Value;
    }

    public async Task<ExportFile> ExportAsync(TicketListQuery query, ExportFormat format, User? exporter, CancellationToken ct = default)
    {
        var rows = await _board.GetRowsAsync(query, ct);

        var now = DateTime.UtcNow;
        var timeZone = TimeZones.Resolve(exporter?.TimeZone, _options.TimeZone);
        var table = TicketExportTable.Build(rows, timeZone, now);

        var stamp = TimeZoneInfo.ConvertTimeFromUtc(now, timeZone).ToString("yyyyMMdd-HHmm");
        return format switch
        {
            ExportFormat.Csv => new ExportFile(CsvExportWriter.Write(table), CsvExportWriter.ContentType, $"ITSM-tickets-{stamp}.csv"),
            _ => new ExportFile(XlsxExportWriter.Write(table), XlsxExportWriter.ContentType, $"ITSM-tickets-{stamp}.xlsx"),
        };
    }
}
