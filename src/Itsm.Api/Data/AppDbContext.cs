using Itsm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itsm.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketAssignee> TicketAssignees => Set<TicketAssignee>();
    public DbSet<TicketObserver> TicketObservers => Set<TicketObserver>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<CommentMention> CommentMentions => Set<CommentMention>();
    public DbSet<TicketStatusEvent> TicketStatusEvents => Set<TicketStatusEvent>();
    public DbSet<TicketFieldChange> TicketFieldChanges => Set<TicketFieldChange>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<SlaPolicy> SlaPolicies => Set<SlaPolicy>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<TicketSystem> TicketSystems => Set<TicketSystem>();
    public DbSet<TicketCategory> TicketCategories => Set<TicketCategory>();
    public DbSet<SavedView> SavedViews => Set<SavedView>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<SettingChangeLog> SettingChangeLogs => Set<SettingChangeLog>();

    /// <summary>
    /// 모든 DateTime은 UTC로 저장한다(DateTime.UtcNow). 그런데 SQL Server datetime2는 Kind를 보존하지 않아
    /// 읽어오면 Kind=Unspecified가 되고, JSON에 "Z" 없이 직렬화돼 브라우저가 로컬(KST) 시각으로 오해한다
    /// (화면에 9시간 이른 시각·"9시간 전"으로 표시되던 문제). 읽을 때 Kind=Utc를 붙여 "...Z"로 나가게 한다.
    /// 컬럼 타입은 그대로라 마이그레이션은 필요 없다.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter()
        : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---- User ----
        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(u => u.Name).IsRequired().HasMaxLength(200);
            entity.Property(u => u.Email).IsRequired().HasMaxLength(320);
            entity.Property(u => u.Department).IsRequired().HasMaxLength(200);
            entity.Property(u => u.Company).IsRequired().HasMaxLength(200);
            entity.Property(u => u.EntraObjectId).HasMaxLength(100);
            entity.Property(u => u.TimeZone).HasMaxLength(64);
            entity.Property(u => u.Locale).HasMaxLength(10);

            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.EntraObjectId).IsUnique().HasFilter("[EntraObjectId] IS NOT NULL");
        });

        // ---- Ticket ----
        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.Property(t => t.TicketNumber).IsRequired().HasMaxLength(20);
            entity.Property(t => t.Title).IsRequired().HasMaxLength(300);
            entity.Property(t => t.Description).IsRequired();

            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(t => t.PingPongReason).HasConversion<string>().HasMaxLength(30);

            // 낙관적 동시성 토큰 — 동시 수정 충돌 감지(CLAUDE.md 결정 기록 "동시 수정 충돌 감지" 참고).
            entity.Property(t => t.RowVersion).IsRowVersion();

            entity.HasIndex(t => t.TicketNumber).IsUnique();
            entity.HasIndex(t => t.Status);
            entity.HasIndex(t => t.UpdatedAt);

            entity.HasOne(t => t.Requester)
                .WithMany()
                .HasForeignKey(t => t.RequesterId)
                .OnDelete(DeleteBehavior.Restrict);

            // 시스템·카테고리는 지우지 않고 "사용 안 함"으로 숨긴다(티켓이 참조하므로). FK는 삭제 제한.
            entity.HasOne(t => t.System)
                .WithMany()
                .HasForeignKey(t => t.SystemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Category)
                .WithMany()
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // 자기참조 FK(중복 티켓). 삭제 시 연쇄삭제 방지.
            entity.HasOne(t => t.DuplicateOfTicket)
                .WithMany()
                .HasForeignKey(t => t.DuplicateOfTicketId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketAssignee (N:M 조인, 복합키) ----
        modelBuilder.Entity<TicketAssignee>(entity =>
        {
            entity.HasKey(ta => new { ta.TicketId, ta.UserId });

            entity.HasOne(ta => ta.Ticket)
                .WithMany(t => t.Assignees)
                .HasForeignKey(ta => ta.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ta => ta.User)
                .WithMany()
                .HasForeignKey(ta => ta.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // 티켓당 대표 담당자(IsPrimary=true)는 하나만 허용.
            entity.HasIndex(ta => ta.TicketId)
                .IsUnique()
                .HasFilter("[IsPrimary] = 1")
                .HasDatabaseName("IX_TicketAssignee_OnePrimaryPerTicket");
        });

        // ---- TicketObserver (참조자 N:M 조인, 복합키) ----
        modelBuilder.Entity<TicketObserver>(entity =>
        {
            entity.HasKey(o => new { o.TicketId, o.UserId });

            // "내가 참조 중인 티켓" 조회(observerId 필터)용.
            entity.HasIndex(o => o.UserId);

            entity.HasOne(o => o.Ticket)
                .WithMany(t => t.Observers)
                .HasForeignKey(o => o.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(o => o.User)
                .WithMany()
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketComment ----
        modelBuilder.Entity<TicketComment>(entity =>
        {
            entity.Property(c => c.Body).IsRequired();

            entity.HasIndex(c => new { c.TicketId, c.CreatedAt });

            entity.HasOne(c => c.Ticket)
                .WithMany(t => t.Comments)
                .HasForeignKey(c => c.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- CommentMention (복합키) ----
        modelBuilder.Entity<CommentMention>(entity =>
        {
            entity.HasKey(m => new { m.CommentId, m.MentionedUserId });

            entity.HasOne(m => m.Comment)
                .WithMany(c => c.Mentions)
                .HasForeignKey(m => m.CommentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.MentionedUser)
                .WithMany()
                .HasForeignKey(m => m.MentionedUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketStatusEvent ----
        modelBuilder.Entity<TicketStatusEvent>(entity =>
        {
            entity.Property(e => e.FromStatus).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.ToStatus).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.PingPongReason).HasConversion<string>().HasMaxLength(30);
            entity.Property(e => e.Reason).HasMaxLength(1000);
            entity.Property(e => e.SystemReason).HasConversion<string>().HasMaxLength(30);

            // SLA 정지 누적 시간 계산(TicketService.CalculatePausedDuration)에서 이 인덱스로
            // 티켓별 IsSlaPauseEvent 이벤트들을 시간순으로 훑는다. 컬럼 캐싱은 하지 않는다.
            entity.HasIndex(e => new { e.TicketId, e.CreatedAt });
            entity.HasIndex(e => new { e.TicketId, e.IsSlaPauseEvent });

            entity.HasOne(e => e.Ticket)
                .WithMany(t => t.StatusEvents)
                .HasForeignKey(e => e.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ChangedBy)
                .WithMany()
                .HasForeignKey(e => e.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketFieldChange (제목·분류·담당자 변경 이력) ----
        modelBuilder.Entity<TicketFieldChange>(entity =>
        {
            entity.Property(c => c.Field).HasConversion<string>().HasMaxLength(30);
            entity.Property(c => c.OldValue).HasMaxLength(1000);
            entity.Property(c => c.NewValue).HasMaxLength(1000);

            entity.HasIndex(c => new { c.TicketId, c.CreatedAt });

            entity.HasOne(c => c.Ticket)
                .WithMany(t => t.FieldChanges)
                .HasForeignKey(c => c.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.ChangedBy)
                .WithMany()
                .HasForeignKey(c => c.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketAttachment ----
        modelBuilder.Entity<TicketAttachment>(entity =>
        {
            entity.Property(a => a.Name).IsRequired().HasMaxLength(300);
            entity.Property(a => a.Url).IsRequired().HasMaxLength(2000);

            entity.HasIndex(a => a.TicketId);

            entity.HasOne(a => a.Ticket)
                .WithMany(t => t.Attachments)
                .HasForeignKey(a => a.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.AddedBy)
                .WithMany()
                .HasForeignKey(a => a.AddedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- SlaPolicy ----
        modelBuilder.Entity<SlaPolicy>(entity =>
        {
            entity.HasIndex(p => p.CategoryId).IsUnique();

            entity.HasOne(p => p.Category)
                .WithMany()
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- TicketSystem / TicketCategory (관리자가 목록 관리하는 티켓 분류) ----
        modelBuilder.Entity<TicketSystem>(entity =>
        {
            entity.Property(s => s.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(s => s.Name).IsUnique();
        });

        modelBuilder.Entity<TicketCategory>(entity =>
        {
            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(c => c.Name).IsUnique();
        });

        // ---- SavedView ----
        modelBuilder.Entity<SavedView>(entity =>
        {
            entity.Property(v => v.Name).IsRequired().HasMaxLength(200);
            entity.Property(v => v.FiltersJson).IsRequired();

            entity.HasIndex(v => v.OwnerUserId);

            entity.HasOne(v => v.Owner)
                .WithMany()
                .HasForeignKey(v => v.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---- AppSetting (관리자 전역 설정) ----
        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.HasKey(s => s.Key);
            entity.Property(s => s.Key).HasMaxLength(100);
            entity.Property(s => s.Value).IsRequired().HasMaxLength(1000);

            entity.HasOne(s => s.UpdatedBy)
                .WithMany()
                .HasForeignKey(s => s.UpdatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- Holiday (관리자가 추가로 등록한 휴일) ----
        modelBuilder.Entity<Holiday>(entity =>
        {
            entity.Property(h => h.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(h => h.Date).IsUnique();

            entity.HasOne(h => h.CreatedBy)
                .WithMany()
                .HasForeignKey(h => h.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- SettingChangeLog (관리자 설정 변경 감사 로그) ----
        modelBuilder.Entity<SettingChangeLog>(entity =>
        {
            entity.Property(l => l.Category).IsRequired().HasMaxLength(30);
            entity.Property(l => l.Target).IsRequired().HasMaxLength(100);
            entity.Property(l => l.Field).IsRequired().HasMaxLength(100);
            entity.Property(l => l.OldValue).HasMaxLength(1000);
            entity.Property(l => l.NewValue).HasMaxLength(1000);

            entity.HasIndex(l => l.ChangedAt);

            entity.HasOne(l => l.ChangedBy)
                .WithMany()
                .HasForeignKey(l => l.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
