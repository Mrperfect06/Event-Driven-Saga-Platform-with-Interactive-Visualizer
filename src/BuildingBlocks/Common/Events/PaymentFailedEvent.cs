using System.Text.Json.Serialization;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when payment processing fails.
/// Triggers compensating transactions: stock release + order cancellation.
/// </summary>
public class PaymentFailedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("reason")]
    public string Reason { get; init; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }
}
