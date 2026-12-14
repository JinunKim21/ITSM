using Itsm.Api.Data;
using Itsm.Api.Domain;

namespace Itsm.Api.Features.Observers;

/// <summary>
/// 참조자 목록을 "원하는 최종 목록"으로 맞춘다 — 상세 모달의 "저장"(PATCH /api/tickets/{id})이 쓴다.
/// 담당자인 사람은 참조자가 될 수 없으므로 목록에 있어도 빼고, 기존 참조자 행이 있으면 지운다
/// (참조자를 담당자로 지정하면 참조자 행 자동 제거 — CLAUDE.md 결정 기록과 같은 규칙).
/// </summary>
public static class ObserverSync
{
    /// <param name="desiredUserIds">원하는 참조자. 이번 요청에서 참조자를 건드리지 않으면 현재 참조자 목록을 넘긴다(담당자 정리만 일어남).</param>
    /// <param name="assigneeUserIds">저장 후의 담당자.</param>
    /// <returns>참조자 구성이 실제로 바뀌었는지. ticket.Observers가 로드돼 있어야 하고, 저장은 호출자가 한다.</returns>
    public static bool Apply(
        AppDbContext db, Ticket ticket, IEnumerable<int> desiredUserIds, IReadOnlySet<int> assigneeUserIds, DateTime now)
    {
        var wanted = desiredUserIds.Where(id => !assigneeUserIds.Contains(id)).ToHashSet();
        var current = ticket.Observers.ToList();

        var toRemove = current.Where(o => !wanted.Contains(o.UserId)).ToList();
        var toAdd = wanted.Where(id => current.All(o => o.UserId != id)).ToList();

        foreach (var o in toRemove) db.TicketObservers.Remove(o);
        foreach (var id in toAdd)
            db.TicketObservers.Add(new TicketObserver { TicketId = ticket.Id, UserId = id, AddedAt = now });

        return toRemove.Count > 0 || toAdd.Count > 0;
    }
}
