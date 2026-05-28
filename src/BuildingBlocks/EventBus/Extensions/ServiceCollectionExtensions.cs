using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.EventBus.Kafka;

namespace OrderPlatform.EventBus.Extensions;

/// <summary>
/// Extension methods for registering Kafka event bus services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers Kafka producer and configuration.
    /// </summary>
    public static IServiceCollection AddKafkaEventBus(
        this IServiceCollection services,
        Action<KafkaOptions> configure)
    {
        services.Configure(configure);
        services.AddSingleton<IEventProducer, KafkaProducer>();
        return services;
    }

    /// <summary>
    /// Registers a Kafka consumer as a hosted background service.
    /// </summary>
    /// <typeparam name="TEvent">The event type to consume.</typeparam>
    /// <typeparam name="THandler">The handler implementation.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="topic">The Kafka topic to subscribe to.</param>
    public static IServiceCollection AddKafkaConsumer<TEvent, THandler>(
        this IServiceCollection services,
        string topic)
        where TEvent : IntegrationEvent
        where THandler : class, IEventConsumer<TEvent>
    {
        services.AddScoped<THandler>();
        services.AddHostedService(sp =>
        {
            var scope = sp.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<THandler>();
            var options = sp.GetRequiredService<IOptions<KafkaOptions>>();
            var logger = sp.GetRequiredService<ILogger<KafkaConsumerService<TEvent>>>();
            return new KafkaConsumerService<TEvent>(handler, options, logger, topic);
        });

        return services;
    }
}
