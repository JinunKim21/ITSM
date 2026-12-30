using Itsm.Api.Domain;
using Itsm.Api.Features.Board;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Sla;

/// <summary>시간은 모두 주말·공휴일을 뺀 시간(WorkingTime)이라 어느 요일에 돌려도 결과가 같다. 해결됨 → 재오픈 사이의 시간은 SLA 경과 시간에서 빠진다(해결 목표 72시간 = 카테고리 기본값 기준).</summary>
[Collection(SqlServerCollection.Name)]
public class ReopenedSlaTests
{
    private readonly SqlServerTestDatabase _db;

    public ReopenedSlaTests(SqlServerTestDatabase db) => _db = db;

    private static TicketStatusEvent Move(TicketStatus from, TicketStatus to, double hoursAgo) =>
        new() { FromStatus = from, ToStatus = to, CreatedAt = WorkingTime.HoursAgo(hoursAgo) };

    private static TicketStatusEvent PingPong(PingPongReason? reason, TicketStatus status, double hoursAgo) =>
        new()
        {
            FromStatus = status, ToStatus = status, PingPongReason = reason, IsSlaPauseEvent = true,
            CreatedAt = WorkingTime.HoursAgo(hoursAgo)
        };

    /// <summary>해결 목표가 72시간인 새 카테고리에 티켓을 만들고, 상세와 목록이 계산한 (초과 여부, 정지 시간)을 돌려준다.</summary>
    private async Task<(bool IsOverdue, double PausedHours)> EvaluateAsync(
        TicketStatus status, double createdHoursAgo, double? resolvedHoursAgo, params TicketStatusEvent[] events)
    {
        var id = await _db.CreateTicketAsync(status);
        var actor = await _db.AnyUserIdAsync();
        string number;
        await using (var db = _db.CreateContext())
        {
            var category = new TicketCategory { Name = $"SLA {Guid.NewGuid():N}", IsActive = true };
            db.TicketCategories.Add(category);
            await db.SaveChangesAsync();
            db.SlaPolicies.Add(new SlaPolicy { CategoryId = category.Id, ResolutionHours = 72, AutoCloseDaysAfterResolved = 3 });

            var ticket = await db.Tickets.SingleAsync(t => t.Id == id);
            ticket.CategoryId = category.Id;
            ticket.CreatedAt = WorkingTime.HoursAgo(createdHoursAgo);
            ticket.ResolvedAt = resolvedHoursAgo is { } h ? WorkingTime.HoursAgo(h) : null;
            number = ticket.TicketNumber;
            foreach (var e in events)
            {
                e.TicketId = id;
                e.ChangedById = actor;
                db.TicketStatusEvents.Add(e);
            }
            await db.SaveChangesAsync();
        }

        await using var read = _db.CreateContext();
        var sla = new SlaCalculator(read);
        var detail = (await new TicketService(read, sla, new FixedCurrentUser(read, actor)).GetTicketDetailAsync(id))!;
        var list = await new BoardService(read, sla).GetTicketListAsync(new TicketListQuery { Search = number });
        var row = Assert.Single(list.Groups.SelectMany(g => g.Items));

        Assert.Equal(detail.IsOverdue, row.IsOverdue); // 목록과 상세가 같은 판단을 해야 한다
        return (detail.IsOverdue, detail.PausedDurationMinutes / 60);
    }

    [Fact]
    public async Task 한시간만에_해결하고_99시간_뒤_재오픈해도_초과가_아니다()
    {
        var (overdue, paused) = await EvaluateAsync(TicketStatus.Reopened, 100, null,
            Move(TicketStatus.InProgress, TicketStatus.Resolved, 99),
            Move(TicketStatus.Resolved, TicketStatus.Reopened, 0));

        Assert.False(overdue);
        Assert.Equal(99, paused, 1);
    }

    [Fact]
    public async Task 재오픈_전후_처리_시간의_합이_목표를_넘으면_초과다()
    {
        // 처리 40시간 → 해결 상태 60시간 → 재오픈 후 40시간 = 경과 80시간
        var (overdue, paused) = await EvaluateAsync(TicketStatus.InProgress, 140, null,
            Move(TicketStatus.InProgress, TicketStatus.Resolved, 100),
            Move(TicketStatus.Resolved, TicketStatus.Reopened, 40),
            Move(TicketStatus.Reopened, TicketStatus.InProgress, 39));

        Assert.True(overdue);
        Assert.Equal(60, paused, 1);
    }

    [Fact]
    public async Task 여러_번_재오픈하면_해결_구간을_모두_빼고_핑퐁_정지도_함께_뺀다()
    {
        // 해결 50 + 해결 60 + 핑퐁 20 = 130시간 제외, 경과 70시간
        var (overdue, paused) = await EvaluateAsync(TicketStatus.InProgress, 200, null,
            PingPong(PingPongReason.UserReply, TicketStatus.InProgress, 199),
            Move(TicketStatus.InProgress, TicketStatus.Resolved, 179),
            PingPong(null, TicketStatus.Resolved, 179), // 해결로 가면서 자동 해제된 이벤트
            Move(TicketStatus.Resolved, TicketStatus.Reopened, 129),
            Move(TicketStatus.Reopened, TicketStatus.InProgress, 128),
            Move(TicketStatus.InProgress, TicketStatus.Resolved, 100),
            Move(TicketStatus.Resolved, TicketStatus.Reopened, 40),
            Move(TicketStatus.Reopened, TicketStatus.InProgress, 39));

        Assert.False(overdue);
        Assert.Equal(130, paused, 1);
    }

    [Fact]
    public async Task 해결됨_티켓은_늦게_해결했으면_그대로_초과다()
    {
        // 80시간 걸려 해결, 그 뒤 50시간 지남 — 아직 재오픈 전이라 해결 구간을 빼면 안 된다
        var (overdue, paused) = await EvaluateAsync(TicketStatus.Resolved, 130, 50,
            Move(TicketStatus.InProgress, TicketStatus.Resolved, 50));

        Assert.True(overdue);
        Assert.Equal(0, paused, 1);
    }
}
