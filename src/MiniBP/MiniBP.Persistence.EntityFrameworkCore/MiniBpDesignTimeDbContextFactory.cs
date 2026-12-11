using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MiniBP.Persistence.EntityFrameworkCore;

internal sealed class MiniBpDesignTimeDbContextFactory : IDesignTimeDbContextFactory<MiniBpDbContext>
{
    public MiniBpDbContext CreateDbContext(string[] args)
    {
        // SQLite is used only for design-time model discovery; migrations avoid provider-specific types.
        var options = new DbContextOptionsBuilder<MiniBpDbContext>()
            .UseSqlite("Data Source=minibp.design.db")
            .Options;

        return new MiniBpDbContext(options);
    }
}
