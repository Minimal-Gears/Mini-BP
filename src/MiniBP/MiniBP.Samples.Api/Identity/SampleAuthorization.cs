using System.Security.Claims;
using MiniBP.BPMS.Abstractions;

namespace MiniBP.Samples.Api.Identity;

public static class SampleAuthorization
{
    public static string? GetUserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier);

    public static bool IsSupervisor(ClaimsPrincipal principal) =>
        principal.IsInRole(SupervisorBootstrapper.RoleName);

    public static bool CanReadDuty(Duty duty, string userId, bool isSupervisor) =>
        isSupervisor
        || string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)
        || (duty.Assignee is null
            && !string.Equals(duty.StepName, "ManagerApproval", StringComparison.OrdinalIgnoreCase));

    public static bool HasParticipated(CaseInstance instance, string userId) =>
        instance.Tracks.Any(track => track.Data.Any(entry =>
            (string.Equals(entry.Key, "startedBy", StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Key, "userId", StringComparison.OrdinalIgnoreCase))
            && string.Equals(entry.Value?.ToString(), userId, StringComparison.OrdinalIgnoreCase)));
}
