using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using MiniBP.BPMS.Abstractions;

namespace MiniBP.Samples.Api.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/", (IWorkflowRegistry workflows) => TypedResults.Ok(new {
            name = "Mini-BP Sample API",
            workflows = workflows.GetAll().Select(workflow => workflow.Name)
        }));

        endpoints.MapGet("/workflows", (IWorkflowRegistry registry) =>
            TypedResults.Ok(registry.GetAll().Select(workflow => new {
                workflow.Name,
                Steps = workflow.Steps.Values.Select(step => new {
                    step.Name,
                    Type = step.Type.ToString(),
                    step.Title,
                    step.FormRoute
                })
            })));

        return endpoints;
    }
}
