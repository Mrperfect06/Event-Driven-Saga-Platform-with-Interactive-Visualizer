namespace OrderPlatform.EventBus.Abstractions;

/// <summary>
/// Abstraction for consuming integration events from Kafka topics.
/// Implementations should be registered as hosted services.
/// </summary>
public interface IEventConsumer<T> where T : IntegrationEvent
{
    /// <summary>
    /// Handles a consumed event. Implement business logic here.
    /// </summary>
    Task HandleAsync(T @event, CancellationToken cancellationToken);
}
