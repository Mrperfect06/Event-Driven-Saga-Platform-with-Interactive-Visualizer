using System.Text.Json.Serialization;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when inventory successfully reserves stock for an order.
/// Triggers payment processing.
/// </summary>
public class StockReservedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("customerId")]
    public string CustomerId { get; init; } = string.Empty;

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; init; }
}
