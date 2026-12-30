using Itsm.Api.Data;
using Itsm.Api.Domain;
using Itsm.Api.Features.Admin;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Itsm.Api.Tests.Sla;

/// <summary>관리자가 추가하는 휴일과, 그 휴일이 SLA 초과·정지 시간·자동 종료에 반영되는지.</summary>
[Collection(SqlServerCollection.Name)]
public class HolidayTests
{
    private readonly SqlServerTestDatabase _db;

    public HolidayTests(SqlServerTestDatabase db) => _db = db;

    [Fact]
    public async Task 추가하고_삭제하면_목록과_변경_이력에_남는다()
    {
        var actor = await _db.AnyUserIdAsync();
        var date = new DateOnly(2040, 3, 14); // 수요일
        await using var db = _db.CreateContext();
        var service = new HolidayService(db);

        var added = await service.AddAsync(new AddHolidayRequest { Date = date, Name = " 창립기념일 " }, actor);
        Assert.True(added.Succeeded, added.Error);
        Assert.Equal(ServiceErrorType.Conflict, (await service.AddAsync(new AddHolidayRequest { Date = date, Name = "중복" }, actor)).ErrorType);

        var list = (await service.GetAsync(2040)).Value!;
        Assert.Equal("창립기념일", list.Single(h => h.Id == added.Value!.Id).Name);
        Assert.Contains(list, h => h.Id == null && h.Date == new DateOnly(2040, 1, 1));
        Assert.Equal(list.OrderBy(h => h.Date).Select(h => h.Date), list.Select(h => h.Date));

        Assert.True((await service.DeleteAsync(added.Value!.Id!.Value, actor)).Succeeded);
        Assert.DoesNotContain((await service.GetAsync(2040)).Value!, h => h.Date == date);
        Assert.Equal(ServiceErrorType.NotFound, (await service.DeleteAsync(added.Value.Id.Value, actor)).ErrorType);

        var logs = await db.SettingChangeLogs.Where(l => l.Category == SettingChangeCategory.Holiday && l.Target == "2040-03-14")
            .OrderBy(l => l.Id).Select(l => new { l.OldValue, l.NewValue }).ToListAsync();
        Assert.Equal([new { OldValue = (string?)null, NewValue = (string?)"창립기념일" }, new { OldValue = (string?)"창립기념일", NewValue = (string?)null }], logs);
    }

    [Theory]
    [InlineData("2040-03-10", "토요일")]
    [InlineData("2040-05-01", "이미 공휴일")]
    [InlineData("2040-03-08", " ")]
    [InlineData("2025-03-05", "지원하지 않는 연도")]
    public async Task 필요_없거나_잘못된_휴일은_거부한다(string date, string name)
    {
        await using var db = _db.CreateContext();
        var result = await new HolidayService(db).AddAsync(
            new AddHolidayRequest { Date = DateOnly.Parse(date), Name = name }, await _db.AnyUserIdAsync());
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task 추가한_휴일은_경과_시간과_정지_시간에서_모두_빠진다()
    {
        var actor = await _db.AnyUserIdAsync();
        var id = await _db.CreateTicketAsync(TicketStatus.InProgress);
        // 2040-03-05(월) 0시 접수, 화 0시~목 0시 정지. 수요일(3/7)이 휴일이면 정지는 24시간만 센다. 금 0시 기준.
        DateTime Kst(int day) => DateTime.SpecifyKind(new DateTime(2040, 3, day).AddHours(-9), DateTimeKind.Utc);

        await using var db = _db.CreateContext();
        db.TicketStatusEvents.AddRange(
            Pause(PingPongReason.UserReply, Kst(6)),
            Pause(null, Kst(8)));
        await db.SaveChangesAsync();
        var service = new HolidayService(db);
        var added = await service.AddAsync(new AddHolidayRequest { Date = new(2040, 3, 7), Name = "휴무" }, actor);
        try
        {
            var sla = new SlaCalculator(db);
            var calendar = await sla.GetCalendarAsync();
            var paused = await sla.CalculatePausedDurationAsync(id, Kst(9), calendar);

            Assert.Equal(24, paused.TotalHours);
            Assert.Equal(48, (calendar.Elapsed(Kst(5), Kst(9)) - paused).TotalHours); // 월 + 목
        }
        finally
        {
            await service.DeleteAsync(added.Value!.Id!.Value, actor);
        }

        TicketStatusEvent Pause(PingPongReason? reason, DateTime at) => new()
        {
            TicketId = id, ChangedById = actor, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.InProgress,
            PingPongReason = reason, IsSlaPauseEvent = true, CreatedAt = at
        };
    }

    [Fact]
    public async Task 자동_종료_기한은_쉬는_날을_빼고_센다()
    {
        var actor = await _db.AnyUserIdAsync();
        var early = await ResolvedTicketAsync(WorkingTime.HoursAgo(71));
        var due = await ResolvedTicketAsync(WorkingTime.HoursAgo(73));

        // 73시간 전과 지금 사이의 온전한 평일 하루를 휴일로 등록하면 49시간만 지난 셈이라 닫히지 않는다.
        var korea = WorkingTime.HoursAgo(73).AddHours(9);
        var calendar = new WorkingCalendar([]);
        var day = DateOnly.FromDateTime(korea).AddDays(1);
        while (calendar.IsDayOff(day)) day = day.AddDays(1);

        await using var db = _db.CreateContext();
        var service = new HolidayService(db);
        var added = await service.AddAsync(new AddHolidayRequest { Date = day, Name = "임시공휴일" }, actor);
        Assert.True(added.Succeeded, added.Error);
        try
        {
            await RunBatchAsync();
            Assert.Equal(TicketStatus.Resolved, await StatusAsync(due));
        }
        finally
        {
            await service.DeleteAsync(added.Value!.Id!.Value, actor);
        }

        await RunBatchAsync();
        Assert.Equal(TicketStatus.Closed, await StatusAsync(due));
        Assert.Equal(TicketStatus.Resolved, await StatusAsync(early));
    }

    /// <summary>자동 종료 3일짜리 새 카테고리의 해결됨 티켓.</summary>
    private async Task<int> ResolvedTicketAsync(DateTime resolvedAt)
    {
        var id = await _db.CreateTicketAsync(TicketStatus.Resolved, resolvedAt);
        await using var db = _db.CreateContext();
        var category = new TicketCategory { Name = $"휴일 {Guid.NewGuid():N}", IsActive = true };
        db.SlaPolicies.Add(new SlaPolicy { Category = category, ResolutionHours = 72, AutoCloseDaysAfterResolved = 3 });
        (await db.Tickets.SingleAsync(t => t.Id == id)).Category = category;
        await db.SaveChangesAsync();
        return id;
    }

    private async Task RunBatchAsync()
    {
        await using var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseSqlServer(_db.ConnectionString))
            .BuildServiceProvider();
        await new AutoCloseBackgroundService(
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<AutoCloseBackgroundService>.Instance)
            .RunOnceAsync(CancellationToken.None);
    }

    private async Task<TicketStatus> StatusAsync(int id)
    {
        await using var db = _db.CreateContext();
        return await db.Tickets.Where(t => t.Id == id).Select(t => t.Status).SingleAsync();
    }
}
