using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Board;

namespace Itsm.Api.Tests.Board;

/// <summary>
/// Group by 목록 = 그룹마다 앞 N건 + 전체 건수. 큰 그룹이 있어도 다른 그룹이 첫 화면에 나와야 하고,
/// "더 보기"로 펼친 그룹만 더 많이 내려준다.
/// </summary>
public class BoardGroupingTests
{
    private static int _nextId = 1;

    private static TicketListItemDto Item(
        TicketStatus status = TicketStatus.Received,
        TicketPriority priority = TicketPriority.Normal,
        int systemId = 1,
        int systemOrder = 1,
        AssigneeDto? primary = null) => new()
    {
        Id = _nextId++,
        TicketNumber = "HD-1",
        Title = "t",
        Status = status,
        Priority = priority,
        SystemId = systemId,
        SystemName = $"system-{systemId}",
        SystemSortOrder = systemOrder,
        CategoryName = "c",
        RequesterName = "r",
        PrimaryAssignee = primary,
    };

    [Fact]
    public void Big_group_does_not_hide_other_groups_and_counts_are_totals()
    {
        var items = Enumerable.Range(0, 80).Select(_ => Item(TicketStatus.Received))
            .Concat(Enumerable.Range(0, 3).Select(_ => Item(TicketStatus.Resolved)))
            .ToList();

        var groups = BoardGrouping.Build(items, "status", groupSize: 10);

        Assert.Equal(["Received", "Resolved"], groups.Select(g => g.Key));
        Assert.Equal(80, groups[0].Count);
        Assert.Equal(10, groups[0].Items.Count);
        Assert.Equal(3, groups[1].Count);
        Assert.Equal(3, groups[1].Items.Count);
    }

    [Fact]
    public void Expanded_group_gets_its_own_limit_and_keeps_input_order()
    {
        var items = Enumerable.Range(0, 50).Select(_ => Item(TicketStatus.Received))
            .Concat(Enumerable.Range(0, 50).Select(_ => Item(TicketStatus.InProgress)))
            .ToList();
        var limits = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["received"] = 30 };

        var groups = BoardGrouping.Build(items, "status", 10, limits);

        var received = groups.Single(g => g.Key == "Received");
        Assert.Equal(items.Take(30).Select(i => i.Id), received.Items.Select(i => i.Id));
        Assert.Equal(10, groups.Single(g => g.Key == "InProgress").Items.Count);
    }

    [Fact]
    public void Groups_follow_workflow_order_and_urgent_first()
    {
        var items = new[] { Item(TicketStatus.Closed), Item(TicketStatus.InProgress), Item(TicketStatus.Received) };
        Assert.Equal(["Received", "InProgress", "Closed"], BoardGrouping.Build(items, "status", 10).Select(g => g.Key));

        var byPriority = new[] { Item(priority: TicketPriority.Normal), Item(priority: TicketPriority.Urgent) };
        Assert.Equal(["Urgent", "Normal"], BoardGrouping.Build(byPriority, "priority", 10).Select(g => g.Key));
    }

    [Fact]
    public void System_groups_follow_admin_sort_order_with_id_keys_and_names()
    {
        // id 5가 표시 순서 1, id 2가 표시 순서 3 — id 순이 아니라 관리자가 정한 순서.
        var items = new[] { Item(systemId: 2, systemOrder: 3), Item(systemId: 5, systemOrder: 1), Item(systemId: 2, systemOrder: 3) };

        var groups = BoardGrouping.Build(items, "system", 10);

        Assert.Equal(["5", "2"], groups.Select(g => g.Key));
        Assert.Equal(["system-5", "system-2"], groups.Select(g => g.Label));
        Assert.Equal(2, groups[1].Count);
    }

    [Fact]
    public void Assignee_groups_put_unassigned_first_then_by_name()
    {
        var kim = new AssigneeDto { UserId = 7, Name = "Kim" };
        var lee = new AssigneeDto { UserId = 3, Name = "Lee" };
        var items = new[] { Item(primary: lee), Item(), Item(primary: kim) };

        var groups = BoardGrouping.Build(items, "assignee", 10);

        Assert.Equal(["unassigned", "7", "3"], groups.Select(g => g.Key));
    }

    [Theory]
    [InlineData(null, true, 0)]
    [InlineData("Received:30,InProgress:50", true, 2)]
    [InlineData("unassigned:20", true, 1)]
    [InlineData("Received", false, 0)]
    [InlineData("Received:0", false, 0)]
    [InlineData("Received:abc", false, 0)]
    public void Parses_group_limits(string? raw, bool ok, int count)
    {
        Assert.Equal(ok, BoardGrouping.TryParseLimits(raw, out var limits));
        if (ok) Assert.Equal(count, limits.Count);
    }
}
