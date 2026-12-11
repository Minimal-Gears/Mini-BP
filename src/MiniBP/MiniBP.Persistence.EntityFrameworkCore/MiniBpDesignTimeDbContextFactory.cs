using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniBP.Persistence.EntityFrameworkCore;

internal sealed class MiniBpDesignTimeDbContextFactory : IDesignTimeDbContextFactory<MiniBpDbContext>
{
    public MiniBpDbContext CreateDbContext(string[] args)
    {
        // SQLite is used only for design-time model discovery. Migrations must stay provider-agnostic:
        // remove the generated .HasColumnType("TEXT")/.HasColumnType("INTEGER") calls from the migration, its
        // Designer file, and MiniBpDbContextModelSnapshot.cs after adding a migration.
        var options = new DbContextOptionsBuilder<MiniBpDbContext>()
            .UseSqlite("Data Source=minibp.design.db")
            .Options;

        return new MiniBpDbContext(options);
    }
}
