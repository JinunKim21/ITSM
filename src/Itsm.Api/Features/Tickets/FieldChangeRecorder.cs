using Itsm.Api.Data;
using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Features.Tickets;

/// <summary>
/// 제목·시스템·카테고리·담당자 변경을 TicketFieldChange로 남긴다(활동 내역에 표시).
/// 바꾸기 전에 <see cref="Capture"/>, 바꾼 뒤 마지막 SaveChanges 전에 <see cref="RecordAsync"/>를 부른다 —
/// 변경과 이력이 같은 트랜잭션으로 저장된다. 두 번 다 ticket.Assignees가 로드돼 있어야 한다.
/// 값은 id가 아니라 그 시점의 이름으로 저장한다(나중에 이름이 바뀌어도 기록은 그대로).
/// </summary>
public static class FieldChangeRecorder
{
    public sealed record Snapshot(string Title, int SystemId, int CategoryId, List<int> AssigneeIds, int? PrimaryId);

    public static Snapshot Capture(Ticket ticket) => new(
        ticket.Title,
        ticket.SystemId,
        ticket.CategoryId,
        ticket.Assignees.Select(a => a.UserId).ToList(),
        ticket.Assignees.FirstOrDefault(a => a.IsPrimary)?.UserId);

    public static async Task RecordAsync(
        AppDbContext db, Ticket ticket, Snapshot before, int actorUserId, DateTime now, CancellationToken ct)
    {
        var after = Capture(ticket);

        void Add(TicketChangeField field, string? oldValue, string? newValue) =>
            db.TicketFieldChanges.Add(new TicketFieldChange
            {
                TicketId = ticket.Id,
                Field = field,
                OldValue = oldValue,
                NewValue = newValue,
                ChangedById = actorUserId,
                CreatedAt = now
            });

        if (before.Title != after.Title)
            Add(TicketChangeField.Title, before.Title, after.Title);

        if (before.SystemId != after.SystemId)
        {
            var names = await db.TicketSystems
                .Where(s => s.Id == before.SystemId || s.Id == after.SystemId)
                .ToDictionaryAsync(s => s.Id, s => s.Name, ct);
            Add(TicketChangeField.System, names[before.SystemId], names[after.SystemId]);
        }

        if (before.CategoryId != after.CategoryId)
        {
            var names = await db.TicketCategories
                .Where(c => c.Id == before.CategoryId || c.Id == after.CategoryId)
                .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
            Add(TicketChangeField.Category, names[before.CategoryId], names[after.CategoryId]);
        }

        var added = after.AssigneeIds.Except(before.AssigneeIds).ToList();
        var removed = before.AssigneeIds.Except(after.AssigneeIds).ToList();
        // 첫 담당자가 자동으로 대표가 되거나 모두 빠져 대표가 없어진 것은 추가·해제 기록으로 충분하다.
        var primaryChanged = before.PrimaryId != null && after.PrimaryId != null && before.PrimaryId != after.PrimaryId;
        if (added.Count == 0 && removed.Count == 0 && !primaryChanged) return;

        var userIds = before.AssigneeIds.Union(after.AssigneeIds).ToList();
        var userNames = await db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        foreach (var id in removed) Add(TicketChangeField.AssigneeRemoved, userNames[id], null);
        foreach (var id in added) Add(TicketChangeField.AssigneeAdded, null, userNames[id]);
        if (primaryChanged)
            Add(TicketChangeField.PrimaryAssignee, userNames[before.PrimaryId!.Value], userNames[after.PrimaryId!.Value]);
    }
}
