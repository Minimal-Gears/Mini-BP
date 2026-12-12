using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MiniBP.BPMS.Abstractions;
using MiniBP.Samples.Api.Contracts;
using MiniBP.Samples.Api.Identity;

namespace MiniBP.Samples.Api.Endpoints;

public static class DutyEndpoints
{
    public static IEndpointRouteBuilder MapDutyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/duties", GetInboxAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapGet("/duties/unassigned", GetUnassignedAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapGet("/duties/participated", GetParticipatedDutiesAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapGet("/duties/all", GetAllDutiesAsync)
            .RequireAuthorization("Supervisor");
        endpoints.MapGet("/duties/{dutyId:guid}", GetDutyAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapPost("/duties/{dutyId:guid}/claim", ClaimDutyAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapPost("/duties/{dutyId:guid}/complete", CompleteDutyAsync)
            .RequireAuthorization("CartableUser");
        endpoints.MapPost("/duties/{dutyId:guid}/comments", AddCommentAsync)
            .RequireAuthorization("CartableUser");

        return endpoints;
    }

    private static async Task<IResult> GetInboxAsync(
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var userId = SampleAuthorization.GetUserId(actor)!;
        return TypedResults.Ok(await dutyService.GetInboxAsync(userId, cancellationToken));
    }

    private static async Task<IResult> GetUnassignedAsync(
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var isSupervisor = SampleAuthorization.IsSupervisor(actor);
        var duties = await dutyService.GetAllDutiesAsync(cancellationToken);
        return TypedResults.Ok(duties.Where(duty =>
            !duty.IsCompleted
            && duty.Assignee is null
            && (isSupervisor || !string.Equals(duty.StepName, "ManagerApproval", StringComparison.OrdinalIgnoreCase))));
    }

    private static async Task<IResult> GetParticipatedDutiesAsync(
        ClaimsPrincipal actor,
        ICaseService caseService,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var userId = SampleAuthorization.GetUserId(actor)!;
        var caseIds = (await caseService.GetCasesAsync(cancellationToken))
            .Where(instance => SampleAuthorization.HasParticipated(instance, userId))
            .Select(instance => instance.Id)
            .ToHashSet();
        var duties = await dutyService.GetAllDutiesAsync(cancellationToken);
        var isSupervisor = SampleAuthorization.IsSupervisor(actor);
        return TypedResults.Ok(duties.Where(duty =>
            caseIds.Contains(duty.CaseId)
            && SampleAuthorization.CanReadDuty(duty, userId, isSupervisor)));
    }

    private static async Task<IResult> GetAllDutiesAsync(
        IDutyService dutyService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await dutyService.GetAllDutiesAsync(cancellationToken));

    private static async Task<IResult> GetDutyAsync(
        Guid dutyId,
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
        if (duty is null) {
            return Results.NotFound();
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        return SampleAuthorization.CanReadDuty(duty, userId, SampleAuthorization.IsSupervisor(actor))
            ? Results.Ok(duty)
            : Results.Forbid();
    }

    private static async Task<IResult> ClaimDutyAsync(
        Guid dutyId,
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
        if (duty is null) {
            return Results.NotFound();
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        var isSupervisor = SampleAuthorization.IsSupervisor(actor);
        if (duty.IsCompleted
            || (duty.Assignee is not null && !string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase))
            || (string.Equals(duty.StepName, "ManagerApproval", StringComparison.OrdinalIgnoreCase) && !isSupervisor)) {
            return Results.Forbid();
        }

        return Results.Ok(await dutyService.ClaimDutyAsync(dutyId, userId, cancellationToken));
    }

    private static async Task<IResult> CompleteDutyAsync(
        Guid dutyId,
        CompleteDutyApiRequest request,
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
        if (duty is null) {
            return Results.NotFound();
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        if (!string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)) {
            return Results.Forbid();
        }

        return Results.Ok(await dutyService.CompleteDutyAsync(dutyId, new CompleteDutyRequest {
            CompletedByUserId = userId,
            TransitionName = request.TransitionName,
            Comment = request.Comment,
            Parameters = request.Parameters
        }, cancellationToken));
    }

    private static async Task<IResult> AddCommentAsync(
        Guid dutyId,
        AddCommentRequest request,
        ClaimsPrincipal actor,
        IDutyService dutyService,
        CancellationToken cancellationToken)
    {
        var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
        if (duty is null) {
            return Results.NotFound();
        }

        var userId = SampleAuthorization.GetUserId(actor)!;
        if (!SampleAuthorization.IsSupervisor(actor)
            && !string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)) {
            return Results.Forbid();
        }

        return Results.Ok(await dutyService.AddCommentAsync(dutyId, userId, request.Text, cancellationToken));
    }
}
