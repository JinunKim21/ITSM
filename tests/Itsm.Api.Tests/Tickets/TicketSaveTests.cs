using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Observers;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Tickets;

/// <summary>
/// 상세 모달의 "저장" = PATCH /api/tickets/{id} 한 번에 상태·담당자·참조자를 한 트랜잭션으로 바꾼다.
/// 하나라도 규칙에 어긋나면 아무것도 저장되지 않고, 바뀐 게 없으면 저장 자체를 하지 않는다.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class TicketSaveTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketSaveTests(SqlServerTestDatabase db) => _db = db;

    private static TicketService Service(AppDbContext db, int actor) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, actor));

    private async Task<List<int>> UserIdsAsync()
    {
        await using var db = _db.CreateContext();
        return await db.Users.OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();
    }

    private async Task<Ticket> LoadAsync(int ticketId)
    {
        await using var db = _db.CreateContext();
        return await db.Tickets.AsNoTracking()
            .Include(t => t.Assignees)
            .Include(t => t.Observers)
            .Include(t => t.StatusEvents)
            .SingleAsync(t => t.Id == ticketId);
    }

    private static AddAssigneeRequest A(int userId, bool primary = false) => new() { UserId = userId, IsPrimary = primary };
    private static AddObserverRequest O(int userId) => new() { UserId = userId };

    private async Task SaveOkAsync(int ticketId, int actor, UpdateTicketRequest request)
    {
        await using var db = _db.CreateContext();
        var result = await Service(db, actor).UpdateTicketAsync(ticketId, actor, request);
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task 상태_담당자_참조자를_한_번에_저장한다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Received);

        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest
        {
            Status = TicketStatus.InProgress,
            Assignees = [A(u[1]), A(u[2])],
            Observers = [O(u[3]), O(u[1])], // u[1]은 담당자이므로 참조자로 넣지 않는다
        });

        var t = await LoadAsync(ticketId);
        Assert.Equal(TicketStatus.InProgress, t.Status);
        Assert.Equal([u[1], u[2]], t.Assignees.Select(a => a.UserId).Order());
        Assert.Equal(u[1], t.Assignees.Single(a => a.IsPrimary).UserId); // 표시가 없으면 첫 항목이 대표
        Assert.Equal([u[3]], t.Observers.Select(o => o.UserId));
        var transition = Assert.Single(t.StatusEvents);
        Assert.Equal((TicketStatus.Received, TicketStatus.InProgress, u[0]), (transition.FromStatus!.Value, transition.ToStatus, transition.ChangedById));
    }

    [Fact]
    public async Task 대표_담당자를_바꾸거나_빼도_대표는_항상_한_명이다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[1], primary: true), A(u[2])] });

        // 대표 교체(유니크 필터 인덱스와 충돌하지 않아야 함)
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[1]), A(u[2], primary: true)] });
        var t = await LoadAsync(ticketId);
        Assert.Equal(u[2], t.Assignees.Single(a => a.IsPrimary).UserId);

        // 대표를 빼면 남은 사람 중 첫 항목이 대표
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[1]), A(u[3])] });
        t = await LoadAsync(ticketId);
        Assert.Equal([u[1], u[3]], t.Assignees.Select(a => a.UserId).Order());
        Assert.Equal(u[1], t.Assignees.Single(a => a.IsPrimary).UserId);

        // 표시 없이 저장하면 기존 대표가 남아 있는 한 유지
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[3]), A(u[1]), A(u[4])] });
        t = await LoadAsync(ticketId);
        Assert.Equal(u[1], t.Assignees.Single(a => a.IsPrimary).UserId);
    }

    [Fact]
    public async Task 참조자를_담당자로_지정하면_참조자에서_빠진다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Observers = [O(u[2]), O(u[3])] });

        // 참조자는 건드리지 않고(Observers=null) 담당자만 바꿔도 정리된다.
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[2])] });

        var t = await LoadAsync(ticketId);
        Assert.Equal([u[2]], t.Assignees.Select(a => a.UserId));
        Assert.Equal([u[3]], t.Observers.Select(o => o.UserId));
    }

    [Fact]
    public async Task 상태_규칙에_어긋나면_담당자도_저장되지_않는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Received);

        await using (var db = _db.CreateContext())
        {
            var result = await Service(db, u[0]).UpdateTicketAsync(ticketId, u[0], new UpdateTicketRequest
            {
                Status = TicketStatus.Resolved, // Received → Resolved는 허용되지 않음
                Assignees = [A(u[1])],
            });
            Assert.False(result.Succeeded);
            Assert.Equal(ServiceErrorType.BadRequest, result.ErrorType);
        }

        var t = await LoadAsync(ticketId);
        Assert.Equal(TicketStatus.Received, t.Status);
        Assert.Empty(t.Assignees);
        Assert.Empty(t.StatusEvents);
    }

    [Fact]
    public async Task 처리중을_벗어나며_SLA_정지가_자동_해제되면_사유_코드를_남긴다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { UpdatePingPongReason = true, PingPongReason = PingPongReason.UserReply });

        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Status = TicketStatus.Resolved });

        var t = await LoadAsync(ticketId);
        var release = t.StatusEvents.Single(e => e.SystemReason != null);
        Assert.Equal(SystemReason.SlaPauseAutoReleased, release.SystemReason);
        Assert.True(release.IsSlaPauseEvent);
        Assert.Null(release.PingPongReason);
        Assert.NotNull(release.Reason); // 한국어 기록 문장도 그대로 남긴다(감사용)
        // 사람이 한 변경(정지 설정, Resolved 전이)에는 코드가 없다
        Assert.Equal(1, t.StatusEvents.Count(e => e.SystemReason != null));

        // 상세 DTO(활동 내역)에도 코드가 실린다 — 화면이 이걸 번역한다
        await using var db = _db.CreateContext();
        var detail = await Service(db, u[0]).GetTicketDetailAsync(ticketId);
        var entry = detail!.Timeline.Single(e => e.StatusEventId == release.Id);
        Assert.Equal(SystemReason.SlaPauseAutoReleased, entry.SystemReason);
    }

    [Fact]
    public async Task 재오픈은_사유가_필요하다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.Resolved, DateTime.UtcNow.AddDays(-1));
        await using var db = _db.CreateContext();
        var service = Service(db, u[0]);

        var noReason = await service.UpdateTicketAsync(ticketId, u[0], new UpdateTicketRequest { Status = TicketStatus.Reopened });
        Assert.False(noReason.Succeeded);

        var withReason = await service.UpdateTicketAsync(ticketId, u[0],
            new UpdateTicketRequest { Status = TicketStatus.Reopened, StatusReason = "재발" });
        Assert.True(withReason.Succeeded, withReason.Error);
        Assert.Equal(TicketStatus.Reopened, withReason.Value!.Status);
    }

    [Fact]
    public async Task 바뀐_게_없으면_저장하지_않아_버전이_그대로다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[1])], Observers = [O(u[2])] });
        var before = await LoadAsync(ticketId);

        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest
        {
            Status = TicketStatus.InProgress,
            UpdatePingPongReason = true,
            PingPongReason = null,
            Assignees = [A(u[1], primary: true)],
            Observers = [O(u[2])],
        });

        var after = await LoadAsync(ticketId);
        Assert.Equal(before.RowVersion, after.RowVersion);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
    }

    [Fact]
    public async Task 보고_있던_버전이_다르면_충돌이고_아무것도_저장되지_않는다()
    {
        var u = await UserIdsAsync();
        var ticketId = await _db.CreateTicketAsync(TicketStatus.InProgress);
        var stale = (await LoadAsync(ticketId)).RowVersion;
        await SaveOkAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[1])] }); // 다른 사람이 먼저 저장

        await using (var db = _db.CreateContext())
        {
            await Assert.ThrowsAsync<VersionConflictException>(() =>
                Service(db, u[0]).UpdateTicketAsync(ticketId, u[0], new UpdateTicketRequest { Assignees = [A(u[2])] }, stale));
        }

        var t = await LoadAsync(ticketId);
        Assert.Equal([u[1]], t.Assignees.Select(a => a.UserId));
    }
}
