using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.StatusWorkflow;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Itsm.Api.Tests.Concurrency;

/// <summary>
/// 동시 수정 충돌 감지 1단계: Ticket.RowVersion으로 서버 안 경합(읽기 → 검사 → 저장 사이에 다른 요청이 끼어드는 경우)을 막는지 검증.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class TicketConcurrencyTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketConcurrencyTests(SqlServerTestDatabase db) => _db = db;

    private static StatusWorkflowService StatusService(AppDbContext db) =>
        new(db, new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, null)));

    private static UpdateTicketStatusRequest SetPingPong(PingPongReason reason) => new()
    {
        Status = TicketStatus.InProgress,
        PingPongReason = reason,
        UpdatePingPongReason = true
    };

    private static Func<DbContext, bool> Touches(int ticketId) => ctx =>
        ctx.ChangeTracker.Entries<Ticket>().Any(e => e.Entity.Id == ticketId && e.State == EntityState.Modified);

    [Fact]
    public async Task 핑퐁_사유를_동시에_걸면_한쪽만_저장되고_SLA_정지_이벤트도_하나만_남는다()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var actorId = await _db.AnyUserIdAsync();

        // A가 티켓을 읽고 저장하기 직전에 B가 먼저 같은 티켓에 핑퐁 사유를 건다.
        var interleave = new InterleaveBeforeSaveInterceptor(Touches(ticketId), async () =>
        {
            await using var dbB = _db.CreateContext();
            var resultB = await StatusService(dbB).UpdateStatusAsync(ticketId, actorId, SetPingPong(PingPongReason.UserReply));
            Assert.True(resultB.Succeeded);
        });

        await using (var dbA = _db.CreateContext(interleave))
        {
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                StatusService(dbA).UpdateStatusAsync(ticketId, actorId, SetPingPong(PingPongReason.VendorCheck)));
        }
        Assert.True(interleave.Fired);

        await using var verify = _db.CreateContext();
        var ticket = await verify.Tickets.SingleAsync(t => t.Id == ticketId);
        Assert.Equal(PingPongReason.UserReply, ticket.PingPongReason);

        // A의 정지 이벤트는 같은 SaveChanges 안이라 함께 롤백돼야 한다 → 이벤트 로그 기반 SLA 계산이 틀어지지 않음.
        var pauseEvents = await verify.TicketStatusEvents.Where(e => e.TicketId == ticketId && e.IsSlaPauseEvent).ToListAsync();
        var pause = Assert.Single(pauseEvents);
        Assert.Equal(PingPongReason.UserReply, pause.PingPongReason);
    }

    [Fact]
    public async Task 충돌이_없으면_그대로_저장되고_RowVersion이_바뀐다()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var actorId = await _db.AnyUserIdAsync();

        byte[] before;
        await using (var read = _db.CreateContext())
            before = (await read.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId)).RowVersion;

        await using (var db = _db.CreateContext())
        {
            var result = await StatusService(db).UpdateStatusAsync(ticketId, actorId,
                new UpdateTicketStatusRequest { Status = TicketStatus.Resolved });
            Assert.True(result.Succeeded);
        }

        await using var verify = _db.CreateContext();
        var ticket = await verify.Tickets.AsNoTracking().SingleAsync(t => t.Id == ticketId);
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.NotEqual(before, ticket.RowVersion);
    }

    [Fact]
    public async Task 자동종료_배치는_그사이_재오픈된_티켓을_닫지_않고_건너뛴다()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Resolved, resolvedAt: DateTime.UtcNow.AddDays(-30));
        var actorId = await _db.AnyUserIdAsync();

        // 배치가 대상을 읽고 저장하기 직전에 사용자가 재오픈한다.
        var interleave = new InterleaveBeforeSaveInterceptor(Touches(ticketId), async () =>
        {
            await using var dbB = _db.CreateContext();
            var reopen = await StatusService(dbB).UpdateStatusAsync(ticketId, actorId,
                new UpdateTicketStatusRequest { Status = TicketStatus.Reopened, Reason = "아직 안 됩니다" });
            Assert.True(reopen.Succeeded);
        });

        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseSqlServer(_db.ConnectionString).AddInterceptors(interleave))
            .BuildServiceProvider();
        var batch = new AutoCloseBackgroundService(
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<AutoCloseBackgroundService>.Instance);

        await batch.RunOnceAsync(CancellationToken.None); // 충돌은 배치 안에서 처리돼야 한다(예외 없음)
        Assert.True(interleave.Fired);

        await using var verify = _db.CreateContext();
        var ticket = await verify.Tickets.SingleAsync(t => t.Id == ticketId);
        Assert.Equal(TicketStatus.Reopened, ticket.Status);
        Assert.Null(ticket.ClosedAt);
        Assert.False(await verify.TicketStatusEvents.AnyAsync(e => e.TicketId == ticketId && e.ToStatus == TicketStatus.Closed));
    }

    [Fact]
    public async Task 자동종료_배치는_충돌이_없으면_대상을_닫는다()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Resolved, resolvedAt: DateTime.UtcNow.AddDays(-30));

        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseSqlServer(_db.ConnectionString))
            .BuildServiceProvider();
        var batch = new AutoCloseBackgroundService(
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<AutoCloseBackgroundService>.Instance);

        await batch.RunOnceAsync(CancellationToken.None);

        await using var verify = _db.CreateContext();
        var ticket = await verify.Tickets.SingleAsync(t => t.Id == ticketId);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.NotNull(ticket.ClosedAt);
    }

    [Fact]
    public async Task 저장에서_담당자를_뺀_뒤_충돌이_나면_담당자_변경도_롤백된다()
    {
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        int actorId, assigneeId;
        await using (var setup = _db.CreateContext())
        {
            var users = await setup.Users.OrderBy(u => u.Id).Select(u => u.Id).Take(2).ToListAsync();
            actorId = users[0];
            assigneeId = users[1];
            setup.TicketAssignees.Add(new TicketAssignee { TicketId = ticketId, UserId = assigneeId, IsPrimary = true, AssignedAt = DateTime.UtcNow });
            await setup.SaveChangesAsync();
        }

        // 담당자 교체(기존 대표 제거 → 새 대표 추가)는 중간 저장이 있고, 티켓 UpdatedAt을 저장하는 마지막 단계에서 충돌이 나도록 끼워 넣는다.
        var interleave = new InterleaveBeforeSaveInterceptor(Touches(ticketId), async () =>
        {
            await using var dbB = _db.CreateContext();
            var t = await dbB.Tickets.SingleAsync(x => x.Id == ticketId);
            t.Title = "다른 사용자가 바꾼 제목";
            await dbB.SaveChangesAsync();
        });

        await using (var dbA = _db.CreateContext(interleave))
        {
            var service = new TicketService(dbA, new SlaCalculator(dbA), new FixedCurrentUser(dbA, null));
            var request = new UpdateTicketRequest { Assignees = [new AddAssigneeRequest { UserId = actorId, IsPrimary = true }] };
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.UpdateTicketAsync(ticketId, actorId, request));
        }
        Assert.True(interleave.Fired);

        await using var verify = _db.CreateContext();
        var assignees = await verify.TicketAssignees.Where(a => a.TicketId == ticketId).ToListAsync();
        var only = Assert.Single(assignees);
        Assert.Equal(assigneeId, only.UserId);
        Assert.True(only.IsPrimary);
    }
}
