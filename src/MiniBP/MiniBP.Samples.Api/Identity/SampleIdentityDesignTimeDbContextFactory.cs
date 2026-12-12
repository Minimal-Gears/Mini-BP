using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniBP.Samples.Api.Identity;

public sealed class SampleIdentityDesignTimeDbContextFactory
    : IDesignTimeDbContextFactory<SampleIdentityDbContext>
{
    public SampleIdentityDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SampleIdentityDbContext>();
        var provider = Environment.GetEnvironmentVariable("Database__Provider") ?? "SQLite";
        switch (provider) {
            case "PostgreSQL":
                optionsBuilder.UseNpgsql(
                    "Host=localhost;Database=MiniBP;Username=postgres",
                    provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
                break;
            case "SqlServer":
                optionsBuilder.UseSqlServer(
                    "Server=localhost;Database=MiniBP;User Id=sa",
                    provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
                break;
            case "SQLite":
                optionsBuilder.UseSqlite(
                    "Data Source=sample-identity-design.db",
                    provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
                break;
            default:
                throw new InvalidOperationException($"Unsupported database provider '{provider}'.");
        }

        var options = optionsBuilder.Options;
        return new SampleIdentityDbContext(options);
    }
}
