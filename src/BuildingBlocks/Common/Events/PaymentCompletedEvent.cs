using System.Text.Json.Serialization;
using OrderPlatform.EventBus.Abstractions;

namespace OrderPlatform.Common.Events;

/// <summary>
/// Published when payment is successfully processed.
/// Triggers order confirmation and customer notification.
/// </summary>
public class PaymentCompletedEvent : IntegrationEvent
{
    [JsonPropertyName("orderId")]
    public Guid OrderId { get; init; }

    [JsonPropertyName("transactionRef")]
    public string TransactionRef { get; init; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    [JsonPropertyName("paidAt")]
    public DateTime PaidAt { get; init; }
}
