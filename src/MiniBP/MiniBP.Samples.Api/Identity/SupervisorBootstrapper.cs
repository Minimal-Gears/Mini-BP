using Microsoft.AspNetCore.Identity;

namespace MiniBP.Samples.Api.Identity;

public static class SupervisorBootstrapper
{
    public const string RoleName = "Supervisor";

    public static async Task ProvisionAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var email = configuration["BootstrapSupervisor:Email"];
        var password = configuration["BootstrapSupervisor:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Both BootstrapSupervisor:Email and BootstrapSupervisor:Password must be configured together.");
        }

        await using var scope = services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        if (!await roleManager.RoleExistsAsync(RoleName))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(RoleName));
            EnsureSucceeded(roleResult, "Could not create the Supervisor role");
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new IdentityUser {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };
            var createResult = await userManager.CreateAsync(user, password);
            EnsureSucceeded(createResult, "Could not create the configured Supervisor account");
        }

        if (!await userManager.IsInRoleAsync(user, RoleName))
        {
            var roleResult = await userManager.AddToRoleAsync(user, RoleName);
            EnsureSucceeded(roleResult, "Could not assign the Supervisor role");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"{message}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }
}
