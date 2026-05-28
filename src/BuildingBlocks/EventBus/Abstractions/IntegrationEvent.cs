using System.Text.Json.Serialization;

namespace OrderPlatform.EventBus.Abstractions;

/// <summary>
/// Base class for all integration events flowing through Kafka.
/// Provides correlation tracking and timestamp metadata.
/// </summary>
public abstract class IntegrationEvent
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; } = Guid.NewGuid();

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    [JsonPropertyName("correlationId")]
    public string CorrelationId { get; init; } = Guid.NewGuid().ToString();

    [JsonPropertyName("eventType")]
    public string EventType => GetType().Name;
}
