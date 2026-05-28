namespace OrderPlatform.EventBus.Abstractions;

/// <summary>
/// Abstraction for publishing integration events to Kafka topics.
/// </summary>
public interface IEventProducer
{
    /// <summary>
    /// Publishes an event to the specified Kafka topic.
    /// </summary>
    /// <typeparam name="T">The event type, must derive from IntegrationEvent.</typeparam>
    /// <param name="topic">The Kafka topic to publish to.</param>
    /// <param name="event">The event payload.</param>
    /// <param name="key">Optional partition key for ordering guarantees.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task PublishAsync<T>(string topic, T @event, string? key = null, CancellationToken cancellationToken = default)
        where T : IntegrationEvent;
}
