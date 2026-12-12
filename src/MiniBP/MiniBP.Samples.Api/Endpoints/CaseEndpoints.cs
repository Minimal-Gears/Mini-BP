using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MiniBP.BPMS.Abstractions;
using MiniBP.Samples.Api.Contracts;
using MiniBP.Samples.Api.Identity;

namespace MiniBP.Samples.Api.Endpoints;

public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCaseEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/cases", StartCaseAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapGet("/cases", GetCasesAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapGet("/cases/{caseId:guid}", GetCaseAsync)
            .RequireAuthorization("CartableUser");

        return endpoints;
    }

    private static async Task<IResult> StartCaseAsync(
        StartWorkflowCaseRequest request,
        ClaimsPrincipal actor,
        ICaseService caseService,
        CancellationToken cancellationToken)
    {
        var userId = SampleAuthorization.GetUserId(actor);
        if (userId is null) {
            return Results.Unauthorized();
        }

        var instance = await caseService.StartCaseAsync(new StartCaseRequest {
            WorkflowName = request.WorkflowName,
            StartedByUserId = userId,
            Parameters = request.Parameters
        }, cancellationToken);

        return TypedResults.Created($"/cases/{instance.Id}", instance);
    }

    private static async Task<IResult> GetCasesAsync(
        ClaimsPrincipal actor,
        ICaseService caseService,
        CancellationToken cancellationToken)
    {
        var instances = await caseService.GetCasesAsync(cancellationToken);
        if (SampleAuthorization.IsSupervisor(actor)) {
            return Results.Ok(instances);
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        return Results.Ok(instances.Where(instance => SampleAuthorization.HasParticipated(instance, userId)));
    }

    private static async Task<IResult> GetCaseAsync(
        Guid caseId,
        ClaimsPrincipal actor,
        ICaseService caseService,
        CancellationToken cancellationToken)
    {
        var instance = await caseService.GetCaseAsync(caseId, cancellationToken);
        if (instance is null) {
            return Results.NotFound();
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        return SampleAuthorization.IsSupervisor(actor) || SampleAuthorization.HasParticipated(instance, userId)
            ? Results.Ok(instance)
            : Results.Forbid();
    }
}
