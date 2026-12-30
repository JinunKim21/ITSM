using System.Data.Common;
using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Itsm.Api.Tests.Reliability;

/// <summary>DB가 저장 도중 끊겨도 한 번만, 빠짐없이 저장되는지. 특히 "커밋은 됐는데 응답을 못 받은" 경우.</summary>
[Collection(SqlServerCollection.Name)]
public class DbRetryTests(SqlServerTestDatabase database)
{
    public enum Failure { 커밋_직전, 커밋_직후, 연결_강제_종료 }

    /// <summary>첫 트랜잭션에서만 한 번 끊는다.</summary>
    private sealed class BreakOnce(Failure failure, string connectionString) : DbTransactionInterceptor
    {
        public bool Fired { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken ct = default)
        {
            if (Fired || failure == Failure.커밋_직후) return result;
            Fired = true;
            if (failure == Failure.커밋_직전) throw new TimeoutException("테스트: 커밋 전에 끊김");

            // 다른 연결에서 이 세션을 실제로 죽인다 → 이어지는 커밋이 진짜 SQL Server 오류로 실패한다.
            var spid = ((SqlConnection)transaction.Connection!).ServerProcessId;
            await using var killer = new SqlConnection(connectionString);
            await killer.OpenAsync(ct);
            await using var kill = new SqlCommand($"KILL {spid}", killer);
            await kill.ExecuteNonQueryAsync(ct);
            return result;
        }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken ct = default)
        {
            if (Fired || failure != Failure.커밋_직후) return Task.CompletedTask;
            Fired = true;
            throw new TimeoutException("테스트: 커밋된 뒤 응답을 못 받음");
        }
    }

    private static TicketService Tickets(AppDbContext db, int userId) =>
        new(db, new SlaCalculator(db), new FixedCurrentUser(db, userId));

    [Theory]
    [InlineData(Failure.커밋_직전)]
    [InlineData(Failure.커밋_직후)]
    [InlineData(Failure.연결_강제_종료)]
    public async Task 티켓_생성_중_끊겨도_정확히_한_건만_만들어진다(Failure failure)
    {
        var userId = await database.AnyUserIdAsync();
        var fault = new BreakOnce(failure, database.ConnectionString);
        await using var db = database.CreateContext(fault);
        var title = $"재시도 {Guid.NewGuid():N}";

        var result = await Tickets(db, userId).CreateTicketAsync(userId, new CreateTicketRequest
        {
            Title = title,
            Description = "내용",
            RequesterId = userId,
            SystemId = await db.TicketSystems.Select(s => s.Id).FirstAsync(),
            CategoryId = await db.TicketCategories.Select(c => c.Id).FirstAsync(),
            Assignees = [new AddAssigneeRequest { UserId = userId, IsPrimary = true }],
            Attachments = [new AddAttachmentRequest { Url = "https://example.com/a.xlsx" }],
        });

        Assert.True(fault.Fired);
        Assert.True(result.Succeeded, result.Error);
        await using var check = database.CreateContext();
        var saved = await check.Tickets.Include(t => t.Assignees).Include(t => t.Attachments).Include(t => t.StatusEvents)
            .SingleAsync(t => t.Title == title);
        Assert.Equal(result.Value!.Id, saved.Id);
        Assert.Single(saved.Assignees);
        Assert.Single(saved.Attachments);
        Assert.Single(saved.StatusEvents);
    }

    [Theory]
    [InlineData(Failure.커밋_직전)]
    [InlineData(Failure.커밋_직후)]
    [InlineData(Failure.연결_강제_종료)]
    public async Task 상세_저장_중_끊겨도_충돌_없이_한_번만_저장된다(Failure failure)
    {
        var userId = await database.AnyUserIdAsync();
        var id = await database.CreateTicketAsync(TicketStatus.InProgress);
        var fault = new BreakOnce(failure, database.ConnectionString);
        await using var db = database.CreateContext(fault);
        var version = await db.Tickets.Where(t => t.Id == id).Select(t => t.RowVersion).SingleAsync();

        var result = await Tickets(db, userId).UpdateTicketAsync(id, userId, new UpdateTicketRequest
        {
            Status = TicketStatus.Resolved,
            Assignees = [new AddAssigneeRequest { UserId = userId, IsPrimary = true }],
        }, version);

        Assert.True(fault.Fired);
        Assert.True(result.Succeeded, result.Error);
        // 알림 메일을 만들 변경 내용도 남아 있어야 한다.
        Assert.Equal(TicketStatus.Resolved, result.Changes!.NewStatus);
        Assert.Equal([userId], result.Changes.AddedAssigneeIds);
        await using var check = database.CreateContext();
        var saved = await check.Tickets.Include(t => t.Assignees).Include(t => t.StatusEvents).SingleAsync(t => t.Id == id);
        Assert.Equal(TicketStatus.Resolved, saved.Status);
        Assert.Single(saved.Assignees);
        Assert.Single(saved.StatusEvents);
    }

    [Theory]
    [InlineData(Failure.커밋_직전)]
    [InlineData(Failure.커밋_직후)]
    public async Task 담당자_추가_중_끊겨도_한_번만_저장되고_알림_대상이_남는다(Failure failure)
    {
        var userId = await database.AnyUserIdAsync();
        var id = await database.CreateTicketAsync(TicketStatus.InProgress);
        var fault = new BreakOnce(failure, database.ConnectionString);
        await using var db = database.CreateContext(fault);

        var result = await new AssigneeService(db, Tickets(db, userId))
            .AddAssigneeAsync(id, userId, new AddAssigneeRequest { UserId = userId });

        Assert.True(fault.Fired);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal([userId], result.Changes!.AddedAssigneeIds);
        await using var check = database.CreateContext();
        Assert.Equal(1, await check.TicketFieldChanges.CountAsync(c => c.TicketId == id));
    }
}
