using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Data;

/// <summary>
/// 개발용 시드 데이터. 사용자 6명, 티켓 10건(다양한 Status/Type/Priority 조합, 일부 핑퐁 정지 상태 포함).
/// 프로덕션에서는 절대 실행하지 않는다 — 호출부(Program.cs)에서 Development 환경으로 제한한다.
/// </summary>
public static class SeedData
{
    public static async Task EnsureSeededAsync(AppDbContext context)
    {
        await context.Database.MigrateAsync();

        if (await context.Users.AnyAsync())
        {
            return; // 이미 시드됨
        }

        var now = DateTime.UtcNow;

        // ---- Users ----
        var minjun = new User { Name = "김민준", Email = "minjun.kim@company.com", Department = "IT지원팀" };
        var seoyeon = new User { Name = "이서연", Email = "seoyeon.lee@company.com", Department = "IT지원팀" };
        var jihoon = new User { Name = "박지훈", Email = "jihoon.park@company.com", Department = "IT지원팀" };
        var yujin = new User { Name = "최유진", Email = "yujin.choi@company.com", Department = "재무팀" };
        var haneul = new User { Name = "정하늘", Email = "haneul.jung@company.com", Department = "영업팀" };
        var dohyun = new User { Name = "강도현", Email = "dohyun.kang@company.com", Department = "마케팅팀" };

        context.Users.AddRange(minjun, seoyeon, jihoon, yujin, haneul, dohyun);
        await context.SaveChangesAsync();

        // ---- SLA Policies (Type x Priority 조합, D-3 자동종료) ----
        var slaPolicies = new List<SlaPolicy>();
        foreach (TicketType type in Enum.GetValues<TicketType>())
        {
            slaPolicies.Add(new SlaPolicy
            {
                Type = type,
                Priority = TicketPriority.Normal,
                FirstResponseHours = 8,
                ResolutionHours = 72,
                AutoCloseDaysAfterResolved = 3
            });
            slaPolicies.Add(new SlaPolicy
            {
                Type = type,
                Priority = TicketPriority.Urgent,
                FirstResponseHours = 2,
                ResolutionHours = 24,
                AutoCloseDaysAfterResolved = 3
            });
        }
        context.SlaPolicies.AddRange(slaPolicies);
        await context.SaveChangesAsync();

        // ---- Tickets ----

        // HD-1033: 접수됨, 아직 담당자 없음
        var t1033 = new Ticket
        {
            TicketNumber = "HD-1033",
            Title = "노트북 배터리가 20분 만에 방전됩니다",
            Description = "충전을 해도 배터리 지속 시간이 급격히 짧아졌습니다. 확인 부탁드립니다.",
            RequesterId = yujin.Id,
            Type = TicketType.Hardware,
            Priority = TicketPriority.Urgent,
            Status = TicketStatus.Received,
            CreatedAt = now.AddDays(-1).AddHours(-2),
            UpdatedAt = now.AddDays(-1).AddHours(-2)
        };

        // HD-1034: 분류중
        var t1034 = new Ticket
        {
            TicketNumber = "HD-1034",
            Title = "사내 그룹웨어 로그인 시 500 오류",
            Description = "그룹웨어 접속 시 간헐적으로 500 에러 페이지가 뜹니다.",
            RequesterId = haneul.Id,
            Type = TicketType.Software,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.Triage,
            CreatedAt = now.AddDays(-3),
            UpdatedAt = now.AddHours(-5)
        };

        // HD-1035: 처리중, 핑퐁 정지(사용자 답변 대기)
        var t1035 = new Ticket
        {
            TicketNumber = "HD-1035",
            Title = "신규 입사자 계정 권한 부여 요청",
            Description = "마케팅팀 신규 입사자의 공유 드라이브 접근 권한이 필요합니다.",
            RequesterId = dohyun.Id,
            Type = TicketType.Account,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.InProgress,
            PingPongReason = Domain.PingPongReason.UserReply,
            CreatedAt = now.AddDays(-4),
            UpdatedAt = now.AddHours(-20)
        };

        // HD-1036: 처리중, 다중 담당자(대표 1명)
        var t1036 = new Ticket
        {
            TicketNumber = "HD-1036",
            Title = "3층 회의실 네트워크 단절",
            Description = "3층 대회의실 유선랜이 간헐적으로 끊깁니다. 화상회의 중 영향 있음.",
            RequesterId = yujin.Id,
            Type = TicketType.Network,
            Priority = TicketPriority.Urgent,
            Status = TicketStatus.InProgress,
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddHours(-3)
        };

        // HD-1037: 해결됨
        var t1037 = new Ticket
        {
            TicketNumber = "HD-1037",
            Title = "모니터 화면 깜빡임 현상",
            Description = "외장 모니터 연결 시 화면이 주기적으로 깜빡입니다.",
            RequesterId = haneul.Id,
            Type = TicketType.Hardware,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.Resolved,
            CreatedAt = now.AddDays(-6),
            UpdatedAt = now.AddDays(-1),
            ResolvedAt = now.AddDays(-1)
        };

        // HD-1038: 해결됨 (자동종료 임박, D-3 기준일 근접)
        var t1038 = new Ticket
        {
            TicketNumber = "HD-1038",
            Title = "라이선스 만료로 디자인 툴 실행 불가",
            Description = "Adobe 라이선스가 만료되어 프로그램이 실행되지 않습니다.",
            RequesterId = dohyun.Id,
            Type = TicketType.Software,
            Priority = TicketPriority.Urgent,
            Status = TicketStatus.Resolved,
            CreatedAt = now.AddDays(-8),
            UpdatedAt = now.AddDays(-3),
            ResolvedAt = now.AddDays(-3)
        };

        // HD-1039: 재오픈됨
        var t1039 = new Ticket
        {
            TicketNumber = "HD-1039",
            Title = "VPN 계정 잠금 반복 발생",
            Description = "VPN 계정이 하루에도 여러 번 잠깁니다. 재발급 이후에도 동일 증상.",
            RequesterId = yujin.Id,
            Type = TicketType.Account,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.Reopened,
            CreatedAt = now.AddDays(-10),
            UpdatedAt = now.AddHours(-6),
            ResolvedAt = now.AddDays(-2)
        };

        // HD-1040: 종료됨
        var t1040 = new Ticket
        {
            TicketNumber = "HD-1040",
            Title = "사무실 이전에 따른 네트워크 포트 이설",
            Description = "5층 좌석 이동에 따라 네트워크 포트 재배선이 완료되었습니다.",
            RequesterId = haneul.Id,
            Type = TicketType.Network,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.Closed,
            CreatedAt = now.AddDays(-15),
            UpdatedAt = now.AddDays(-9),
            ResolvedAt = now.AddDays(-12),
            ClosedAt = now.AddDays(-9)
        };

        // HD-1041: 처리중, 핑퐁 정지(외부 업체 확인중)
        var t1041 = new Ticket
        {
            TicketNumber = "HD-1041",
            Title = "프린터 정기 점검 후 인쇄 품질 저하",
            Description = "제조사 정기 점검 이후 인쇄물에 줄무늬가 발생합니다.",
            RequesterId = dohyun.Id,
            Type = TicketType.Hardware,
            Priority = TicketPriority.Urgent,
            Status = TicketStatus.InProgress,
            PingPongReason = Domain.PingPongReason.VendorCheck,
            CreatedAt = now.AddDays(-2).AddHours(-6),
            UpdatedAt = now.AddHours(-30)
        };

        // HD-1042: 처리중, 핑퐁 정지(조건 변경 대기) + 댓글/멘션 포함
        var t1042 = new Ticket
        {
            TicketNumber = "HD-1042",
            Title = "재무 시스템 배치 작업 지연 알림 오탐",
            Description = "야간 배치 완료 후에도 지연 알림 메일이 발송됩니다.",
            RequesterId = yujin.Id,
            Type = TicketType.Software,
            Priority = TicketPriority.Normal,
            Status = TicketStatus.InProgress,
            PingPongReason = Domain.PingPongReason.ConditionChange,
            CreatedAt = now.AddDays(-1).AddHours(-4),
            UpdatedAt = now.AddHours(-1)
        };

        context.Tickets.AddRange(t1033, t1034, t1035, t1036, t1037, t1038, t1039, t1040, t1041, t1042);
        await context.SaveChangesAsync();

        // ---- Assignees ----
        context.TicketAssignees.AddRange(
            new TicketAssignee { TicketId = t1035.Id, UserId = seoyeon.Id, IsPrimary = true, AssignedAt = t1035.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1036.Id, UserId = minjun.Id, IsPrimary = true, AssignedAt = t1036.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1036.Id, UserId = jihoon.Id, IsPrimary = false, AssignedAt = t1036.CreatedAt.AddHours(2) },
            new TicketAssignee { TicketId = t1037.Id, UserId = minjun.Id, IsPrimary = true, AssignedAt = t1037.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1038.Id, UserId = seoyeon.Id, IsPrimary = true, AssignedAt = t1038.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1039.Id, UserId = jihoon.Id, IsPrimary = true, AssignedAt = t1039.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1040.Id, UserId = minjun.Id, IsPrimary = true, AssignedAt = t1040.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1041.Id, UserId = jihoon.Id, IsPrimary = true, AssignedAt = t1041.CreatedAt.AddHours(1) },
            new TicketAssignee { TicketId = t1042.Id, UserId = seoyeon.Id, IsPrimary = true, AssignedAt = t1042.CreatedAt.AddHours(1) }
        );

        // ---- Status events (상태 전이 이력 + 핑퐁 정지/재개 이벤트) ----
        context.TicketStatusEvents.AddRange(
            // HD-1035: Received -> Triage -> InProgress -> (핑퐁 정지)
            new TicketStatusEvent { TicketId = t1035.Id, FromStatus = null, ToStatus = TicketStatus.Received, ChangedById = seoyeon.Id, CreatedAt = t1035.CreatedAt },
            new TicketStatusEvent { TicketId = t1035.Id, FromStatus = TicketStatus.Received, ToStatus = TicketStatus.InProgress, ChangedById = seoyeon.Id, CreatedAt = t1035.CreatedAt.AddHours(2) },
            new TicketStatusEvent { TicketId = t1035.Id, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.InProgress, PingPongReason = Domain.PingPongReason.UserReply, IsSlaPauseEvent = true, ChangedById = seoyeon.Id, Reason = "사용자 회신 대기", CreatedAt = now.AddHours(-20) },

            // HD-1039: Resolved -> Reopened (Reason 필수)
            new TicketStatusEvent { TicketId = t1039.Id, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.Resolved, ChangedById = jihoon.Id, CreatedAt = now.AddDays(-2) },
            new TicketStatusEvent { TicketId = t1039.Id, FromStatus = TicketStatus.Resolved, ToStatus = TicketStatus.Reopened, ChangedById = jihoon.Id, Reason = "동일 증상 재발", CreatedAt = now.AddHours(-6) },

            // HD-1040: 정상 종료 흐름
            new TicketStatusEvent { TicketId = t1040.Id, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.Resolved, ChangedById = minjun.Id, CreatedAt = now.AddDays(-12) },
            new TicketStatusEvent { TicketId = t1040.Id, FromStatus = TicketStatus.Resolved, ToStatus = TicketStatus.Closed, ChangedById = minjun.Id, CreatedAt = now.AddDays(-9) },

            // HD-1041: 핑퐁 정지(업체 확인중)
            new TicketStatusEvent { TicketId = t1041.Id, FromStatus = TicketStatus.Received, ToStatus = TicketStatus.InProgress, ChangedById = jihoon.Id, CreatedAt = t1041.CreatedAt.AddHours(3) },
            new TicketStatusEvent { TicketId = t1041.Id, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.InProgress, PingPongReason = Domain.PingPongReason.VendorCheck, IsSlaPauseEvent = true, ChangedById = jihoon.Id, Reason = "프린터 제조사 원격 점검 요청", CreatedAt = now.AddHours(-30) },

            // HD-1042: 핑퐁 정지(조건 변경 대기)
            new TicketStatusEvent { TicketId = t1042.Id, FromStatus = TicketStatus.Received, ToStatus = TicketStatus.InProgress, ChangedById = seoyeon.Id, CreatedAt = t1042.CreatedAt.AddHours(1) },
            new TicketStatusEvent { TicketId = t1042.Id, FromStatus = TicketStatus.InProgress, ToStatus = TicketStatus.InProgress, PingPongReason = Domain.PingPongReason.ConditionChange, IsSlaPauseEvent = true, ChangedById = seoyeon.Id, Reason = "야간 배치 재실행 결과 대기", CreatedAt = now.AddHours(-1) }
        );

        // ---- Comments (공개 댓글 / 내부 메모 혼합, @멘션 포함) ----
        var commentOnT1035 = new TicketComment
        {
            TicketId = t1035.Id,
            AuthorId = seoyeon.Id,
            Body = "권한 신청서에 부서장 승인이 누락되어 있어 요청자에게 재확인 요청드렸습니다.",
            IsInternal = true,
            CreatedAt = now.AddHours(-20)
        };

        var commentOnT1042Public = new TicketComment
        {
            TicketId = t1042.Id,
            AuthorId = seoyeon.Id,
            Body = "야간 배치 스케줄을 조정했습니다. 익일 오전 결과 확인 후 안내드리겠습니다.",
            IsInternal = false,
            CreatedAt = now.AddHours(-2)
        };

        var commentOnT1042Internal = new TicketComment
        {
            TicketId = t1042.Id,
            AuthorId = jihoon.Id,
            Body = "@이서연 배치 재실행 결과 나오면 저도 공유 부탁드려요.",
            IsInternal = true,
            CreatedAt = now.AddHours(-1).AddMinutes(-30)
        };

        context.TicketComments.AddRange(commentOnT1035, commentOnT1042Public, commentOnT1042Internal);
        await context.SaveChangesAsync();

        context.CommentMentions.Add(new CommentMention
        {
            CommentId = commentOnT1042Internal.Id,
            MentionedUserId = seoyeon.Id
        });

        await context.SaveChangesAsync();
    }
}
