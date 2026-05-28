using System.Text.Json.Serialization;

namespace OrderPlatform.Common.Models;

/// <summary>
/// Represents a single item in an order.
/// </summary>
public class OrderItem
{
    [JsonPropertyName("productId")]
    public Guid ProductId { get; set; }

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("unitPrice")]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("totalPrice")]
    public decimal TotalPrice => Quantity * UnitPrice;
}
