using Itsm.Api.Domain;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Comments;
using Itsm.Api.Features.Observers;
using Itsm.Api.Features.Sla;
using Itsm.Api.Shared;

namespace Itsm.Api.Features.Tickets;

/// <summary>
/// Ticket 엔티티(Requester/System/Category/Assignees/Observers/Comments/StatusEvents/FieldChanges가 Include된 상태) → TicketDetailDto 변환.
/// 담당자·참조자·상태 변경 API도 모두 변경 후 상세 DTO를 돌려주므로 공용으로 분리했다.
/// </summary>
public static class TicketDetailMapper
{
    /// <param name="viewer">상세를 보는 현재 사용자(null = 비로그인). 이 티켓의 담당자가 아니면 내부 메모를 빼고, 첨부 삭제 가능 여부도 이 사람 기준.</param>
    public static TicketDetailDto Map(Ticket ticket, TimeSpan pausedDuration, Dictionary<int, SlaPolicy> slaPolicies, WorkingCalendar calendar, User? viewer)
    {
        var canViewInternal = InternalNoteAccess.CanView(ticket.Assignees, viewer?.Id);

        // 댓글(TicketComment)·상태변경 로그(TicketStatusEvent)·필드 변경 이력(TicketFieldChange)은 DB에서는 분리된 테이블이지만,
        // 상세 화면 타임라인에서만 시간순으로 병합한다 (설계 원칙, CLAUDE.md 참고).
        var timeline = new List<TicketTimelineEntryDto>();

        timeline.AddRange(ticket.Comments.Where(c => canViewInternal || !c.IsInternal).Select(c => new TicketTimelineEntryDto
        {
            Kind = "Comment",
            CreatedAt = c.CreatedAt,
            CommentId = c.Id,
            AuthorId = c.AuthorId,
            AuthorName = c.Author.Name,
            Body = c.Body,
            IsInternal = c.IsInternal,
            MentionedUserIds = c.Mentions.Select(m => m.MentionedUserId).ToList()
        }));

        timeline.AddRange(ticket.StatusEvents.Select(e => new TicketTimelineEntryDto
        {
            Kind = "StatusChange",
            CreatedAt = e.CreatedAt,
            StatusEventId = e.Id,
            FromStatus = e.FromStatus,
            ToStatus = e.ToStatus,
            PingPongReason = e.PingPongReason,
            IsSlaPauseEvent = e.IsSlaPauseEvent,
            ChangedById = e.ChangedById,
            ChangedByName = e.ChangedBy.Name,
            Reason = e.Reason,
            SystemReason = e.SystemReason,
            SystemReasonValue = e.SystemReasonValue
        }));

        timeline.AddRange(ticket.FieldChanges.OrderBy(c => c.Id).Select(c => new TicketTimelineEntryDto
        {
            Kind = "FieldChange",
            CreatedAt = c.CreatedAt,
            FieldChangeId = c.Id,
            Field = c.Field,
            OldValue = c.OldValue,
            NewValue = c.NewValue,
            ChangedById = c.ChangedById,
            ChangedByName = c.ChangedBy.Name
        }));

        timeline = timeline.OrderBy(e => e.CreatedAt).ToList();

        return new TicketDetailDto
        {
            Id = ticket.Id,
            TicketNumber = ticket.TicketNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            RequesterId = ticket.RequesterId,
            RequesterName = ticket.Requester.Name,
            RequesterCompany = ticket.Requester.Company,
            SystemId = ticket.SystemId,
            SystemName = ticket.System.Name,
            CategoryId = ticket.CategoryId,
            CategoryName = ticket.Category.Name,
            Status = ticket.Status,
            PingPongReason = ticket.PingPongReason,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            DuplicateOfTicketId = ticket.DuplicateOfTicketId,
            Version = TicketVersion.Format(ticket.RowVersion),
            Assignees = ticket.Assignees
                .OrderByDescending(a => a.IsPrimary)
                .ThenBy(a => a.AssignedAt)
                .Select(AssigneeDto.From)
                .ToList(),
            Observers = ticket.Observers
                .OrderBy(o => o.AddedAt)
                .Select(ObserverDto.From)
                .ToList(),
            Attachments = ticket.Attachments
                .OrderBy(a => a.AddedAt).ThenBy(a => a.Id)
                .Select(a => AttachmentDto.From(a, ticket.Status != TicketStatus.Closed && AttachmentRules.CanDelete(a, ticket.Assignees, viewer)))
                .ToList(),
            IsSlaPaused = ticket.PingPongReason != null,
            IsOverdue = SlaCalculator.ComputeIsOverdue(ticket, pausedDuration, slaPolicies, calendar),
            PausedDurationMinutes = pausedDuration.TotalMinutes,
            CanViewInternalNotes = canViewInternal,
            Timeline = timeline
        };
    }
}
