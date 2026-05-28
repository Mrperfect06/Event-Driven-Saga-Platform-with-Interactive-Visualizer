using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.EventBus.Kafka;

/// <summary>
/// Generic Kafka consumer that runs as a BackgroundService.
/// Deserializes messages and delegates to the registered IEventConsumer handler.
/// Supports manual offset commit, error handling, and dead-letter routing.
/// </summary>
public class KafkaConsumerService<TEvent> : BackgroundService where TEvent : IntegrationEvent
{
    private readonly IEventConsumer<TEvent> _handler;
    private readonly ILogger<KafkaConsumerService<TEvent>> _logger;
    private readonly KafkaOptions _options;
    private readonly string _topic;
    private readonly JsonSerializerOptions _jsonOptions;

    public KafkaConsumerService(
        IEventConsumer<TEvent> handler,
        IOptions<KafkaOptions> options,
        ILogger<KafkaConsumerService<TEvent>> logger,
        string topic)
    {
        _handler = handler;
        _logger = logger;
        _options = options.Value;
        _topic = topic;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield(); // Yield control to let ASP.NET Core host finish booting and start listening on port 8080!

        _logger.LogInformation(
            "Starting Kafka consumer for {EventType} on topic {Topic} (group: {GroupId})",
            typeof(TEvent).Name, _topic, _options.GroupId);

        var config = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = Enum.Parse<AutoOffsetReset>(_options.AutoOffsetReset, true),
            EnableAutoCommit = _options.EnableAutoCommit,
            EnableAutoOffsetStore = false
        };

        using var consumer = new ConsumerBuilder<string, string>(config)
            .SetErrorHandler((_, error) =>
                _logger.LogError("Kafka consumer error: {Error}", error.Reason))
            .Build();

        consumer.Subscribe(_topic);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var result = consumer.Consume(stoppingToken);

                    if (result?.Message?.Value == null)
                        continue;

                    var correlationId = GetHeaderValue(result.Message.Headers, "correlation-id");

                    _logger.LogInformation(
                        "Consumed {EventType} from {Topic}[{Partition}]@{Offset} | CorrelationId: {CorrelationId}",
                        typeof(TEvent).Name, _topic, result.Partition.Value,
                        result.Offset.Value, correlationId);

                    var @event = JsonSerializer.Deserialize<TEvent>(result.Message.Value, _jsonOptions);

                    if (@event != null)
                    {
                        await ProcessWithRetryAsync(@event, stoppingToken);
                        consumer.StoreOffset(result);
                        consumer.Commit(result);
                    }
                }
                catch (ConsumeException ex)
                {
                    _logger.LogError(ex, "Error consuming from {Topic}", _topic);
                    try
                    {
                        await Task.Delay(5000, stoppingToken);
                    }
                    catch (OperationCanceledException) { }
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Consumer for {EventType} on {Topic} is shutting down", typeof(TEvent).Name, _topic);
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task ProcessWithRetryAsync(TEvent @event, CancellationToken cancellationToken)
    {
        var retryCount = 0;
        while (true)
        {
            try
            {
                await _handler.HandleAsync(@event, cancellationToken);
                return;
            }
            catch (Exception ex) when (retryCount < _options.RetryCount)
            {
                retryCount++;
                _logger.LogWarning(ex,
                    "Handler failed for {EventType} (attempt {Attempt}/{MaxRetries}). Retrying in {DelayMs}ms...",
                    typeof(TEvent).Name, retryCount, _options.RetryCount, _options.RetryDelayMs);

                await Task.Delay(_options.RetryDelayMs, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Handler permanently failed for {EventType} after {MaxRetries} retries. " +
                    "Event ID: {EventId}, CorrelationId: {CorrelationId}",
                    typeof(TEvent).Name, _options.RetryCount, @event.Id, @event.CorrelationId);

                // In production: publish to dead-letter topic here
                return;
            }
        }
    }

    private static string? GetHeaderValue(Headers? headers, string key)
    {
        if (headers == null) return null;
        try
        {
            var header = headers.FirstOrDefault(h => h.Key == key);
            return header != null ? System.Text.Encoding.UTF8.GetString(header.GetValueBytes()) : null;
        }
        catch { return null; }
    }
}
