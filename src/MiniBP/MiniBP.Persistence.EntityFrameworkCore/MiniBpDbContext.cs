using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;

namespace MiniBP.Persistence.EntityFrameworkCore;

public sealed class MiniBpDbContext(
    DbContextOptions<MiniBpDbContext> options,
    IOptions<MiniBpPersistenceOptions>? persistenceOptions = null) : DbContext(options)
{
    internal DbSet<CaseEntity> Cases => Set<CaseEntity>();
    internal DbSet<CaseParameterEntity> CaseParameters => Set<CaseParameterEntity>();
    internal DbSet<TrackEntity> Tracks => Set<TrackEntity>();
    internal DbSet<DutyEntity> Duties => Set<DutyEntity>();
    internal DbSet<DutyCommentEntity> DutyComments => Set<DutyCommentEntity>();

    internal string Schema { get; } = persistenceOptions?.Value.Schema ?? "";

    internal bool ApplySchemaOnSqlite { get; } = persistenceOptions?.Value.ApplySchemaOnSqlite ?? false;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // SQLite has no schemas, so the schema is only applied there while generating a migration
        // (the design-time factory forces it) and the shipped migration is schema-qualified for the
        // relational servers.
        if (!string.IsNullOrWhiteSpace(Schema) && (ApplySchemaOnSqlite || !IsSqlite())) {
            modelBuilder.HasDefaultSchema(Schema);
        }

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

    private bool IsSqlite()
    {
        return string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal);
    }
}

/// <summary>The default cache key ignores the schema, which would reuse a model built for another schema.</summary>
internal sealed class MiniBpModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return context is MiniBpDbContext miniBp
            ? (context.GetType(), miniBp.Schema, miniBp.ApplySchemaOnSqlite, designTime)
            : context.GetType();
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
