using Itsm.Api.Data;
using Itsm.Api.Domain;

namespace Itsm.Api.Features.Assignees;

/// <summary>
/// 담당자 목록을 "원하는 최종 목록"으로 맞춘다 — 상세 모달의 "저장"(PATCH /api/tickets/{id})이 쓴다.
/// 대표 담당자: 목록에서 IsPrimary=true인 첫 사람 → 없으면 기존 대표(남아 있으면) → 없으면 첫 사람.
/// 참조자 정리(담당자가 된 사람의 참조자 행 제거)는 ObserverSync가 한다.
/// </summary>
public static class AssigneeSync
{
    /// <summary>
    /// ticket.Assignees가 로드돼 있어야 한다. 대표 담당자 유니크 인덱스(IX_TicketAssignee_OnePrimaryPerTicket) 때문에
    /// "제거·강등"을 먼저 저장하고 나서 "추가·승격"을 하므로 중간에 SaveChanges가 한 번 일어날 수 있다 —
    /// 호출자가 트랜잭션으로 묶고, 마지막 저장도 호출자가 한다.
    /// </summary>
    /// <returns>담당자 구성이 실제로 바뀌었는지.</returns>
    public static async Task<bool> ApplyAsync(
        AppDbContext db, Ticket ticket, IReadOnlyList<AddAssigneeRequest> desired, DateTime now, CancellationToken ct)
    {
        var wanted = desired.DistinctBy(a => a.UserId).ToList();
        var wantedIds = wanted.Select(a => a.UserId).ToHashSet();
        var current = ticket.Assignees.ToList();

        var currentPrimaryId = current.FirstOrDefault(a => a.IsPrimary)?.UserId;
        var primaryId = wanted.FirstOrDefault(a => a.IsPrimary)?.UserId
            ?? (currentPrimaryId is int keep && wantedIds.Contains(keep) ? keep : wanted.FirstOrDefault()?.UserId);

        var toRemove = current.Where(a => !wantedIds.Contains(a.UserId)).ToList();
        var toDemote = current.Where(a => wantedIds.Contains(a.UserId) && a.IsPrimary && a.UserId != primaryId).ToList();
        var toPromote = current.FirstOrDefault(a => a.UserId == primaryId && !a.IsPrimary);
        var toAdd = wanted.Where(a => current.All(c => c.UserId != a.UserId)).ToList();

        if (toRemove.Count == 0 && toDemote.Count == 0 && toPromote == null && toAdd.Count == 0)
            return false;

        // 1단계: 빠지는 사람 제거 + 대표 내리기 → 저장(대표 자리를 먼저 비운다)
        foreach (var a in toRemove) db.TicketAssignees.Remove(a);
        foreach (var a in toDemote) a.IsPrimary = false;
        if (toRemove.Count > 0 || toDemote.Count > 0)
            await db.SaveChangesAsync(ct);

        // 2단계: 새 사람 추가 + 대표 올리기(저장은 호출자)
        if (toPromote != null) toPromote.IsPrimary = true;
        foreach (var a in toAdd)
        {
            db.TicketAssignees.Add(new TicketAssignee
            {
                TicketId = ticket.Id,
                UserId = a.UserId,
                IsPrimary = a.UserId == primaryId,
                AssignedAt = now
            });
        }
        return true;
    }
}
