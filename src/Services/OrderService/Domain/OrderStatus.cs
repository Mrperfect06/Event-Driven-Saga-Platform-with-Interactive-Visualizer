namespace OrderPlatform.OrderService.Domain;

public enum OrderStatus
{
    Pending,
    StockReserved,
    Confirmed,
    Cancelled,
    Failed
}
