namespace OrderPlatform.EventBus.Kafka;

/// <summary>
/// Configuration options for Kafka producer and consumer.
/// </summary>
public class KafkaOptions
{
    public const string SectionName = "Kafka";

    /// <summary>Kafka bootstrap servers (e.g., "localhost:9092").</summary>
    public string BootstrapServers { get; set; } = "localhost:9092";

    /// <summary>Consumer group ID for this service.</summary>
    public string GroupId { get; set; } = string.Empty;

    /// <summary>Enable auto-commit of offsets.</summary>
    public bool EnableAutoCommit { get; set; } = false;

    /// <summary>Auto offset reset policy (earliest/latest).</summary>
    public string AutoOffsetReset { get; set; } = "earliest";

    /// <summary>Number of retry attempts for transient failures.</summary>
    public int RetryCount { get; set; } = 3;

    /// <summary>Delay in milliseconds between retries.</summary>
    public int RetryDelayMs { get; set; } = 1000;
}
