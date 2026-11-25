using MiniBP.BPMS.Abstractions;

namespace MiniBP.Samples.Api.Workflows;

public static class AdvertisementWorkflow
{
    public static WorkflowDefinition Build() =>
        WorkflowBuilder
            .Create("Advertisement")
            .StartWith("CreateAdvertisement")
            // .Then("CreateAdvertisement")
            // .UserStep("CreateAdvertisement", step => step.Title("Create Advertisement")
            //     .AssignmentRule(AssignmentRules.Fixed("sample-user")))
            .Then("ReviewAdvertisement")
            .UserStep("ReviewAdvertisement", step => step.Title("Review Advertisement")
                .AssignmentRule(AssignmentRules.Claiming()))
            .ManualTransition("Publish")
            .To("Published")
            .OnBeforeTransition((context, _) => {
                context.Case.FlowParameters["publishTime"] = DateTimeOffset.UtcNow;
                return Task.CompletedTask;
            })
            .EndWith("Published")
            .ManualTransition("Reject")
            .To("Rejected")
            .EndWith("Rejected")
            .Build();
}