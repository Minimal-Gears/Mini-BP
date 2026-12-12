using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using MiniBP.Samples.Api.Identity;

namespace MiniBP.Samples.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("/auth").MapIdentityApi<IdentityUser>();
        endpoints.MapGet("/auth/me", (ClaimsPrincipal actor) => TypedResults.Ok(new {
            Id = SampleAuthorization.GetUserId(actor),
            Email = actor.FindFirstValue(ClaimTypes.Email),
            IsSupervisor = SampleAuthorization.IsSupervisor(actor)
        })).RequireAuthorization("CartableUser");

        return endpoints;
    }
}
