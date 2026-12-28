using System.Data.Common;
using Itsm.Api.Data;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared.Auth;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Itsm.Api.Tests.Notifications;

/// <summary>티켓이 저장된 직후 사용자가 창을 닫아 요청이 취소돼도 생성 알림 메일은 대기열에 들어간다.</summary>
[Collection(SqlServerCollection.Name)]
public class TicketCreatedAfterDisconnectTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketCreatedAfterDisconnectTests(SqlServerTestDatabase db) => _db = db;

    /// <summary>트랜잭션이 시작되거나 커밋된 순간에 요청을 취소한다(= 그때 창을 닫음).</summary>
    private sealed class DisconnectInterceptor(CancellationTokenSource request, bool afterCommit) : DbTransactionInterceptor
    {
        public override ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection,
            TransactionEndEventData eventData, DbTransaction result, CancellationToken cancellationToken = default)
        {
            if (!afterCommit) request.Cancel();
            return ValueTask.FromResult(result);
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction,
            TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (afterCommit) request.Cancel();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeQueue : IEmailQueue
    {
        public List<EmailMessage> Sent { get; } = [];
        public void Enqueue(EmailMessage message) => Sent.Add(message);
    }

    private async Task<(TicketsController Controller, FakeQueue Queue, CreateTicketRequest Request)> ArrangeAsync(AppDbContext db)
    {
        var userId = await _db.AnyUserIdAsync();
        var currentUser = new FixedCurrentUser(db, userId);
        var queue = new FakeQueue();
        var notifications = new TicketNotificationService(db, queue,
            Options.Create(new NotificationOptions { Email = { Enabled = true } }),
            Options.Create(new SmtpOptions { Host = "smtp.test", FromAddress = "itsm@test" }),
            NullLogger<TicketNotificationService>.Instance);
        var controller = new TicketsController(new TicketService(db, new SlaCalculator(db), currentUser), notifications)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = new ServiceCollection().AddSingleton<ICurrentUser>(currentUser).BuildServiceProvider()
                }
            }
        };
        var request = new CreateTicketRequest
        {
            Title = $"창 닫기 {Guid.NewGuid():N}",
            Description = "저장 직후 창을 닫음",
            RequesterId = userId,
            SystemId = await db.TicketSystems.Where(s => s.IsActive).Select(s => s.Id).FirstAsync(),
            CategoryId = await db.TicketCategories.Where(c => c.IsActive).Select(c => c.Id).FirstAsync()
        };
        return (controller, queue, request);
    }

    [Fact]
    public async Task 저장_직후_창을_닫아도_알림_메일은_만들어진다()
    {
        using var aborted = new CancellationTokenSource();
        await using var db = _db.CreateContext(new DisconnectInterceptor(aborted, afterCommit: true));
        var (controller, queue, request) = await ArrangeAsync(db);

        var error = await Record.ExceptionAsync(() => controller.CreateTicket(request, aborted.Token));

        Assert.True(aborted.IsCancellationRequested);
        await using var verify = _db.CreateContext();
        Assert.True(await verify.Tickets.AnyAsync(t => t.Title == request.Title));
        Assert.Contains(request.Title, Assert.Single(queue.Sent).Subject);
        Assert.Null(error);
    }

    [Fact]
    public async Task 저장이_끝나기_전에_창을_닫으면_티켓도_메일도_만들어지지_않는다()
    {
        using var aborted = new CancellationTokenSource();
        await using var db = _db.CreateContext(new DisconnectInterceptor(aborted, afterCommit: false));
        var (controller, queue, request) = await ArrangeAsync(db);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.CreateTicket(request, aborted.Token));

        await using var verify = _db.CreateContext();
        Assert.False(await verify.Tickets.AnyAsync(t => t.Title == request.Title));
        Assert.Empty(queue.Sent);
    }
}
