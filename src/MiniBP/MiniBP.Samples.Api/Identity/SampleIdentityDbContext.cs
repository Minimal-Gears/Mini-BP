using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MiniBP.Samples.Api.Identity;

public sealed class SampleIdentityDbContext(DbContextOptions<SampleIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // Keep nullable unique indexes consistent across the supported providers.
        builder.Entity<IdentityUser>()
            .HasIndex(user => user.NormalizedUserName)
            .IsUnique()
            .HasFilter(null);
        builder.Entity<IdentityRole>()
            .HasIndex(role => role.NormalizedName)
            .IsUnique()
            .HasFilter(null);
    }
}
