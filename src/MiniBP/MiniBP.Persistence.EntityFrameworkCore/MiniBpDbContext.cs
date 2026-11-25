using Microsoft.EntityFrameworkCore;

namespace MiniBP.Persistence.EntityFrameworkCore;

public sealed class MiniBpDbContext(DbContextOptions<MiniBpDbContext> options) : DbContext(options)
{
    internal DbSet<CaseEntity> Cases => Set<CaseEntity>();
    internal DbSet<CaseParameterEntity> CaseParameters => Set<CaseParameterEntity>();
    internal DbSet<TrackEntity> Tracks => Set<TrackEntity>();
    internal DbSet<DutyEntity> Duties => Set<DutyEntity>();
    internal DbSet<DutyCommentEntity> DutyComments => Set<DutyCommentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CaseEntity>(entity => {
            entity.ToTable("Cases");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.WorkflowName).IsRequired();
            entity.Property(item => item.CurrentStep).IsRequired();
            entity.HasIndex(item => item.CreatedAtUtc);
            entity.HasMany(item => item.Parameters).WithOne().HasForeignKey(item => item.CaseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(item => item.Tracks).WithOne().HasForeignKey(item => item.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CaseParameterEntity>(entity => {
            entity.ToTable("CaseParameters");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).IsRequired();
            entity.Property(item => item.ValueJson).IsRequired();
            entity.HasIndex(item => item.CaseId);
        });

        modelBuilder.Entity<TrackEntity>(entity => {
            entity.ToTable("CaseTracks");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Message).IsRequired();
            entity.Property(item => item.DataJson).IsRequired();
            entity.HasIndex(item => new { item.CaseId, item.CreatedAtUtc });
        });

        modelBuilder.Entity<DutyEntity>(entity => {
            entity.ToTable("Duties");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.StepName).IsRequired();
            entity.Property(item => item.Title).IsRequired();
            entity.HasIndex(item => new { item.CaseId, item.CompletedAtUtc });
            entity.HasOne<CaseEntity>().WithMany().HasForeignKey(item => item.CaseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(item => item.Comments).WithOne().HasForeignKey(item => item.DutyId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DutyCommentEntity>(entity => {
            entity.ToTable("DutyComments");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.AuthorUserId).IsRequired();
            entity.Property(item => item.Text).IsRequired();
            entity.HasIndex(item => new { item.DutyId, item.CreatedAtUtc });
        });
    }
}

internal sealed class CaseEntity
{
    public Guid Id { get; set; }
    public string WorkflowName { get; set; } = "";
    public string CurrentStep { get; set; } = "";
    public int Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public List<CaseParameterEntity> Parameters { get; set; } = [];
    public List<TrackEntity> Tracks { get; set; } = [];
}

internal sealed class CaseParameterEntity
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string Name { get; set; } = "";
    public string ValueJson { get; set; } = "";
}

internal sealed class TrackEntity
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public int Type { get; set; }
    public string Message { get; set; } = "";
    public string DataJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtUtc { get; set; }
}

internal sealed class DutyEntity
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string StepName { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Assignee { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public List<DutyCommentEntity> Comments { get; set; } = [];
}

internal sealed class DutyCommentEntity
{
    public Guid Id { get; set; }
    public Guid DutyId { get; set; }
    public string AuthorUserId { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
}
