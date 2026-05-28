using System.Text.Json.Serialization;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when an order is confirmed after successful payment.
/// Triggers customer notification.
/// </summary>
public class OrderConfirmedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("customerId")]
    public string CustomerId { get; init; } = string.Empty;

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; init; }

    [JsonPropertyName("transactionRef")]
    public string TransactionRef { get; init; } = string.Empty;
}
