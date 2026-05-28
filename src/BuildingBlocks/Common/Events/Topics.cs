namespace OrderPlatform.Common.Events;

/// <summary>
/// Contains all Kafka topic names used across the platform.
/// </summary>
public static class Topics
{
    public const string OrderEvents = "order-events";
    public const string InventoryEvents = "inventory-events";
    public const string PaymentEvents = "payment-events";
    public const string NotificationEvents = "notification-events";
    public const string DeadLetterQueue = "dead-letter-queue";
}
