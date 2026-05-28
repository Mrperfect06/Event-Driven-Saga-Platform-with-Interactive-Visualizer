using System.Text.Json.Serialization;
using OrderPlatform.Common.Models;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when a new order is created. Triggers inventory reservation.
/// </summary>
public class OrderCreatedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("customerId")]
    public string CustomerId { get; init; } = string.Empty;

    [JsonPropertyName("items")]
    public List<OrderItem> Items { get; init; } = new();

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; init; }
}
