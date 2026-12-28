using Itsm.Api.Domain;

namespace Itsm.Api.Shared;

/// <summary>
/// 저장 한 번에 실제로 바뀐 것 중 알림에 필요한 부분. 서비스가 저장에 성공한 뒤 ServiceResult.Changes로 돌려주고,
/// 컨트롤러가 ITicketNotificationService에 넘긴다(저장 1번 = 한 사람에게 메일 1통).
/// </summary>
/// <param name="AddedAssigneeIds">이번 저장으로 새로 담당자가 된 사람(이미 담당자였으면 빠짐).</param>
/// <param name="NewStatus">상태가 바뀌었으면 바뀐 뒤 상태, 아니면 null.</param>
/// <param name="StatusReason">상태 변경 사유(재오픈 사유 등).</param>
public sealed record TicketChanges(
    IReadOnlyList<int> AddedAssigneeIds, TicketStatus? NewStatus = null, string? StatusReason = null);
