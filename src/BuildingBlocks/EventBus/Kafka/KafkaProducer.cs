using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.EventBus.Kafka;

/// <summary>
/// Kafka producer implementation using Confluent.Kafka.
/// Handles serialization, delivery guarantees, and error logging.
/// </summary>
public class KafkaProducer : IEventProducer, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaProducer> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public KafkaProducer(IOptions<KafkaOptions> options, ILogger<KafkaProducer> logger)
    {
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        var config = new ProducerConfig
        {
            BootstrapServers = options.Value.BootstrapServers,
            Acks = Acks.All,
            EnableIdempotence = true,
            MaxInFlight = 5,
            MessageSendMaxRetries = options.Value.RetryCount,
            RetryBackoffMs = options.Value.RetryDelayMs
        };

        _producer = new ProducerBuilder<string, string>(config)
            .SetErrorHandler((_, error) =>
                _logger.LogError("Kafka producer error: {Error}", error.Reason))
            .Build();
    }

    public async Task PublishAsync<T>(string topic, T @event, string? key = null,
        CancellationToken cancellationToken = default) where T : IntegrationEvent
    {
        var messageKey = key ?? @event.Id.ToString();
        var messageValue = JsonSerializer.Serialize(@event, @event.GetType(), _jsonOptions);

        var message = new Message<string, string>
        {
            Key = messageKey,
            Value = messageValue,
            Headers = new Headers
            {
                { "event-type", System.Text.Encoding.UTF8.GetBytes(@event.EventType) },
                { "correlation-id", System.Text.Encoding.UTF8.GetBytes(@event.CorrelationId) }
            }
        };

        try
        {
            var result = await _producer.ProduceAsync(topic, message, cancellationToken);

            _logger.LogInformation(
                "Published {EventType} to {Topic}[{Partition}]@{Offset} | CorrelationId: {CorrelationId}",
                @event.EventType, topic, result.Partition.Value,
                result.Offset.Value, @event.CorrelationId);
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex,
                "Failed to publish {EventType} to {Topic} | CorrelationId: {CorrelationId}",
                @event.EventType, topic, @event.CorrelationId);
            throw;
        }
    }

    public void Dispose()
    {
        _producer?.Flush(TimeSpan.FromSeconds(10));
        _producer?.Dispose();
    }
}
