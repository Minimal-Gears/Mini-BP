using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace MiniBP.Samples.Api.Identity;

public sealed class SampleUserClaimsPrincipalFactory(
    UserManager<IdentityUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<IdentityUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(IdentityUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!identity.HasClaim(identity.RoleClaimType, SupervisorBootstrapper.RoleName))
        {
            identity.AddClaim(new Claim(identity.RoleClaimType, "User"));
        }

        return identity;
    }
}
