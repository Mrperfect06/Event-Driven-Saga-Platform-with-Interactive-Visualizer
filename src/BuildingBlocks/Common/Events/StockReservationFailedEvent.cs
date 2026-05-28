using System.Text.Json.Serialization;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when inventory cannot fulfill the order.
/// Triggers order cancellation (compensating transaction).
/// </summary>
public class StockReservationFailedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("reason")]
    public string Reason { get; init; } = string.Empty;
}
