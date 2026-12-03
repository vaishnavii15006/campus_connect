using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Shared.Messaging;

public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(string queueOrTopicName, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : class;
}

/// <summary>
/// Publishes integration events to Azure Service Bus when configured, and logs locally otherwise.
/// </summary>
public sealed class AzureServiceBusPublisher : IIntegrationEventPublisher, IAsyncDisposable
{
    private readonly ServiceBusClient? _client;
    private readonly ILogger<AzureServiceBusPublisher> _logger;

    public AzureServiceBusPublisher(IConfiguration configuration, ILogger<AzureServiceBusPublisher> logger)
    {
        _logger = logger;
        var connectionString = configuration["ServiceBus:ConnectionString"]
            ?? configuration.GetConnectionString("ServiceBus");

        if (!string.IsNullOrWhiteSpace(connectionString) && !connectionString.Contains("REPLACE_WITH"))
        {
            _client = new ServiceBusClient(connectionString);
        }
    }

    public async Task PublishAsync<TEvent>(string queueOrTopicName, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : class
    {
        var payload = JsonSerializer.Serialize(integrationEvent);

        if (_client is null)
        {
            _logger.LogInformation(
                "[ServiceBus-LocalFallback] Event {EventType} prepared for destination {Destination}: {Payload}",
                typeof(TEvent).Name,
                queueOrTopicName,
                payload);
            return;
        }

        await using var sender = _client.CreateSender(queueOrTopicName);
        var message = new ServiceBusMessage(payload)
        {
            ContentType = "application/json",
            Subject = typeof(TEvent).Name
        };

        await sender.SendMessageAsync(message, cancellationToken);
        _logger.LogInformation("Published {EventType} to Azure Service Bus entity {Destination}.", typeof(TEvent).Name, queueOrTopicName);
    }

    public async ValueTask DisposeAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }
    }
}
