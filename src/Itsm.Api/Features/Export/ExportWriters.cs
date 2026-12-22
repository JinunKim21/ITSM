using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Export;

/// <summary>Excel(.xlsx) — ClosedXML(MIT). 머리글 굵게·고정, 자동 필터, 시각은 날짜 서식 셀(정렬·필터가 되게).</summary>
public static class XlsxExportWriter
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static byte[] Write(TicketExportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(new LocalizedText("티켓", "Tickets").Current);

        for (var c = 0; c < table.Columns.Count; c++)
        {
            var column = table.Columns[c];
            sheet.Cell(1, c + 1).Value = column.Header.Current;
            sheet.Column(c + 1).Width = column.Width;
            if (column.IsTime)
                sheet.Column(c + 1).Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
        }

        for (var r = 0; r < table.Rows.Count; r++)
        {
            var row = table.Rows[r];
            for (var c = 0; c < row.Length; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                switch (row[c])
                {
                    case DateTime time:
                        cell.Value = time;
                        break;
                    case string text:
                        // 문자열 셀로만 넣는다 — "="로 시작하는 제목도 수식으로 바뀌지 않는다.
                        cell.Value = text;
                        break;
                }
            }
        }

        var header = sheet.Row(1);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, Math.Max(1, table.Rows.Count + 1), table.Columns.Count).SetAutoFilter();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}

/// <summary>
/// CSV — UTF-8(BOM 포함: Excel이 한글을 깨뜨리지 않게), 쉼표 구분, RFC 4180 따옴표 규칙, 줄바꿈 CRLF.
/// 수식 주입 방지: =, +, -, @, 탭, CR로 시작하는 값은 앞에 '를 붙인다(Excel이 CSV를 열 때 수식으로 실행하지 않게).
/// </summary>
public static class CsvExportWriter
{
    public const string ContentType = "text/csv; charset=utf-8";

    public static byte[] Write(TicketExportTable table)
    {
        var sb = new StringBuilder();
        AppendLine(sb, table.Columns.Select(c => c.Header.Current));
        foreach (var row in table.Rows)
            AppendLine(sb, row.Select(Format));

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        return [.. preamble, .. body];
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        DateTime time => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        string text => text,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static void AppendLine(StringBuilder sb, IEnumerable<string?> values)
    {
        var first = true;
        foreach (var value in values)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append(Escape(value));
        }
        sb.Append("\r\n");
    }

    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
