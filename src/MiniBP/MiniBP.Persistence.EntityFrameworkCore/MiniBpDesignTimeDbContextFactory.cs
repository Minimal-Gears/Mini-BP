using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Options;

namespace MiniBP.Persistence.EntityFrameworkCore;

internal sealed class MiniBpDesignTimeDbContextFactory : IDesignTimeDbContextFactory<MiniBpDbContext>
{
    public MiniBpDbContext CreateDbContext(string[] args)
    {
        // SQLite is used only for design-time model discovery, so generated migrations omit
        // provider-specific store types (.HasColumnType("TEXT"), .HasColumnType("INTEGER")) and stay usable
        // for SQL Server and PostgreSQL. SQLite ignores default schemas, so the schema is forced
        // into the model here to keep the shipped migrations schema-qualified.
        var schema = Environment.GetEnvironmentVariable("MINIBP_DESIGN_SCHEMA");
        var options = new DbContextOptionsBuilder<MiniBpDbContext>()
            .UseSqlite("Data Source=minibp.design.db")
            .Options;

        return new MiniBpDbContext(
            options,
            Options.Create(new MiniBpPersistenceOptions {
                Schema = string.IsNullOrWhiteSpace(schema) ? MiniBpPersistenceOptions.DefaultSchema : schema,
                ApplySchemaOnSqlite = true
            }));
    }
}
