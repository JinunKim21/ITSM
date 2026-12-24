using Itsm.Api.Features.Sla;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Tests.Tickets;

/// <summary>티켓 번호 채번: 동시에 등록해도 모두 성공하고 번호가 겹치거나 건너뛰지 않는지 검증.</summary>
[Collection(SqlServerCollection.Name)]
public class TicketNumberTests
{
    private readonly SqlServerTestDatabase _db;

    public TicketNumberTests(SqlServerTestDatabase db) => _db = db;

    [Fact]
    public async Task 동시에_여러_건을_등록해도_모두_성공하고_번호가_이어진다()
    {
        const int count = 20;
        var userId = await _db.AnyUserIdAsync();
        int systemId, categoryId;
        await using (var setup = _db.CreateContext())
        {
            systemId = await setup.TicketSystems.Where(s => s.IsActive).Select(s => s.Id).FirstAsync();
            categoryId = await setup.TicketCategories.Where(c => c.IsActive).Select(c => c.Id).FirstAsync();
        }

        var results = await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(async () =>
        {
            await using var db = _db.CreateContext();
            var service = new TicketService(db, new SlaCalculator(db), new FixedCurrentUser(db, null));
            return await service.CreateTicketAsync(userId, new CreateTicketRequest
            {
                Title = $"동시 등록 {i}",
                Description = "내용",
                RequesterId = userId,
                SystemId = systemId,
                CategoryId = categoryId
            });
        })));

        Assert.All(results, r => Assert.True(r.Succeeded));
        var numbers = results.Select(r => int.Parse(r.Value!.TicketNumber["HD-".Length..])).Order().ToList();
        Assert.Equal(Enumerable.Range(numbers[0], count), numbers);
    }
}
