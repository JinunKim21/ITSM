using Itsm.Api.Features.Board;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Localization;

namespace Itsm.Api.Features.Export;

/// <summary>
/// 내보내기 표(머리글 + 행). 파일 형식(xlsx/csv)과 무관하게 여기서 내용을 정하고, 쓰는 건 각 Writer가 한다.
/// 셀 값은 string, DateTime(이미 내보내는 사람 시간대로 바꾼 시각) 또는 null(빈 칸).
/// 문구는 요청 언어(Accept-Language)를 따른다. 사람이 입력한 제목·이름·시스템/카테고리 이름은 그대로.
/// </summary>
public sealed class TicketExportTable
{
    public required IReadOnlyList<ExportColumn> Columns { get; init; }
    public required IReadOnlyList<object?[]> Rows { get; init; }

    /// <summary>
    /// 기본 컬럼(2026-12-22 사용자 결정): 번호·제목·상태·지연 사유·시스템·카테고리·요청자·요청자 회사(2026-12-30 추가)·요청자 부서·대표 담당자·담당자 전체·
    /// 생성/수정/해결/종료 시각·SLA 초과. 요청 내용(본문)은 넣지 않는다.
    /// </summary>
    public static TicketExportTable Build(IEnumerable<BoardRow> rows, TimeZoneInfo timeZone, DateTime nowUtc)
    {
        // 시각 컬럼 머리글에 시간대를 붙인다 — 파일을 받은 다른 사람이 어느 시간대 기준인지 알 수 있게.
        var tz = TimeZones.OffsetLabel(timeZone, nowUtc);
        DateTime? Local(DateTime? utc) =>
            utc is DateTime u ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(u, DateTimeKind.Utc), timeZone) : null;

        var columns = new ExportColumn[]
        {
            new(new("번호", "Ticket #"), 12),
            new(new("제목", "Title"), 50),
            new(new("상태", "Status"), 10),
            new(new("지연 사유", "Waiting reason"), 22),
            new(new("시스템", "System"), 18),
            new(new("카테고리", "Category"), 20),
            new(new("요청자", "Requester"), 14),
            new(new("요청자 회사", "Requester company"), 20),
            new(new("요청자 부서", "Requester dept."), 18),
            new(new("대표 담당자", "Primary assignee"), 14),
            new(new("담당자", "Assignees"), 28),
            new(new($"생성 시각 ({tz})", $"Created ({tz})"), 17, IsTime: true),
            new(new($"수정 시각 ({tz})", $"Updated ({tz})"), 17, IsTime: true),
            new(new($"해결 시각 ({tz})", $"Resolved ({tz})"), 17, IsTime: true),
            new(new($"종료 시각 ({tz})", $"Closed ({tz})"), 17, IsTime: true),
            new(new("SLA 초과", "SLA overdue"), 10),
        };

        var yes = new LocalizedText("예", "Yes").Current;
        var no = new LocalizedText("아니오", "No").Current;

        var data = rows.Select(r =>
        {
            var t = r.Ticket;
            var primary = t.Assignees.FirstOrDefault(a => a.IsPrimary);
            // 대표 먼저, 나머지는 지정 순서대로
            var assignees = t.Assignees
                .OrderByDescending(a => a.IsPrimary)
                .ThenBy(a => a.AssignedAt)
                .Select(a => a.User.Name);

            return new object?[]
            {
                t.TicketNumber,
                t.Title,
                EnumLabels.Status[t.Status].Current,
                t.PingPongReason is { } reason ? EnumLabels.PingPong[reason].Current : null,
                t.System.Name,
                t.Category.Name,
                t.Requester.Name,
                string.IsNullOrWhiteSpace(t.Requester.Company) ? null : t.Requester.Company,
                string.IsNullOrWhiteSpace(t.Requester.Department) ? null : t.Requester.Department,
                primary?.User.Name,
                string.Join(", ", assignees),
                Local(t.CreatedAt),
                Local(t.UpdatedAt),
                Local(t.ResolvedAt),
                Local(t.ClosedAt),
                r.Item.IsOverdue ? yes : no,
            };
        }).ToList();

        return new TicketExportTable { Columns = columns, Rows = data };
    }
}

/// <param name="Header">머리글(요청 언어로 고름).</param>
/// <param name="Width">xlsx 열 너비(문자 수 기준).</param>
/// <param name="IsTime">시각 컬럼 — xlsx는 날짜 서식, csv는 "yyyy-MM-dd HH:mm".</param>
public sealed record ExportColumn(LocalizedText Header, double Width, bool IsTime = false);
