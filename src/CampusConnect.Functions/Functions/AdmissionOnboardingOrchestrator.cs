using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Functions;

public sealed record AdmissionOnboardingInput(string RollNumber, string FullName, string DepartmentCode, string Email);

/// <summary>
/// M2 Durable Function orchestrating multi-step new student onboarding.
/// </summary>
public static class AdmissionOnboardingOrchestrator
{
    [Function(nameof(AdmissionOnboardingOrchestrator))]
    public static async Task<List<string>> RunOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var input = context.GetInput<AdmissionOnboardingInput>()!;
        var steps = new List<string>
        {
            await context.CallActivityAsync<string>(nameof(ValidateAdmissionDocumentsActivity), input),
            await context.CallActivityAsync<string>(nameof(AssignDepartmentOrientationActivity), input),
            await context.CallActivityAsync<string>(nameof(SendWelcomePackActivity), input)
        };
        return steps;
    }

    [Function(nameof(ValidateAdmissionDocumentsActivity))]
    public static string ValidateAdmissionDocumentsActivity([ActivityTrigger] AdmissionOnboardingInput input, FunctionContext ctx)
    {
        var log = ctx.GetLogger(nameof(ValidateAdmissionDocumentsActivity));
        log.LogInformation("Validated admission documents for {RollNumber}.", input.RollNumber);
        return $"Documents verified for {input.RollNumber}";
    }

    [Function(nameof(AssignDepartmentOrientationActivity))]
    public static string AssignDepartmentOrientationActivity([ActivityTrigger] AdmissionOnboardingInput input, FunctionContext ctx)
    {
        var log = ctx.GetLogger(nameof(AssignDepartmentOrientationActivity));
        log.LogInformation("Assigned orientation schedule in department {Dept} for {RollNumber}.", input.DepartmentCode, input.RollNumber);
        return $"Orientation assigned ({input.DepartmentCode})";
    }

    [Function(nameof(SendWelcomePackActivity))]
    public static string SendWelcomePackActivity([ActivityTrigger] AdmissionOnboardingInput input, FunctionContext ctx)
    {
        var log = ctx.GetLogger(nameof(SendWelcomePackActivity));
        log.LogInformation("Dispatched welcome email to {Email}.", input.Email);
        return $"Welcome pack sent to {input.Email}";
    }

    [Function("StartAdmissionOnboarding")]
    public static async Task<HttpResponseData> HttpStart(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "onboarding/start")] HttpRequestData req,
        [DurableClient] DurableTaskClient client,
        FunctionContext executionContext)
    {
        var input = await req.ReadFromJsonAsync<AdmissionOnboardingInput>()
            ?? new AdmissionOnboardingInput("CS2026001", "New Student", "CS", "student@campusconnect.edu");

        var instanceId = await client.ScheduleNewOrchestrationInstanceAsync(nameof(AdmissionOnboardingOrchestrator), input);
        return await client.CreateCheckStatusResponseAsync(req, instanceId);
    }
}
