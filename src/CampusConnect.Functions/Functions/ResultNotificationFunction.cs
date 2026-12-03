using System.Text.Json;
using Azure;
using Azure.Messaging.EventGrid;
using CampusConnect.Shared.Events;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Functions;

public sealed class ResultNotificationFunction(
    IConfiguration configuration,
    ILogger<ResultNotificationFunction> logger)
{
    /// <summary>
    /// Service Bus trigger listening to result-published queue and emitting an Event Grid notification event.
    /// </summary>
    [Function(nameof(ResultNotificationFunction))]
    public async Task Run(
        [ServiceBusTrigger("result-published", Connection = "ServiceBusConnection")] string messageBody,
        CancellationToken ct)
    {
        var evt = JsonSerializer.Deserialize<ResultPublishedEvent>(messageBody);
        if (evt is null)
        {
            logger.LogWarning("Received empty or malformed ResultPublishedEvent payload.");
            return;
        }

        logger.LogInformation(
            "Processing ResultPublishedEvent for {CourseCode} ({ExamTitle}) covering {Count} students.",
            evt.CourseCode,
            evt.ExamTitle,
            evt.StudentResults.Count);

        var topicEndpoint = configuration["EventGridTopicEndpoint"];
        var topicKey = configuration["EventGridTopicKey"];
        if (!string.IsNullOrWhiteSpace(topicEndpoint) && !string.IsNullOrWhiteSpace(topicKey))
        {
            var client = new EventGridPublisherClient(new Uri(topicEndpoint), new AzureKeyCredential(topicKey));
            var gridEvent = new EventGridEvent(
                subject: $"CampusConnect/Exams/{evt.CourseCode}/{evt.ExamId}",
                eventType: "CampusConnect.Exam.ResultPublished",
                dataVersion: "1.0",
                data: evt);
            await client.SendEventAsync(gridEvent, ct);
        }
        else
        {
            logger.LogInformation("[EventGrid-LocalFallback] CampusConnect.Exam.ResultPublished event logged for {CourseCode}.", evt.CourseCode);
        }
    }
}
