using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.NotificationService.Services;

namespace OrderPlatform.NotificationService.Consumers;

public class OrderConfirmedConsumer : IEventConsumer<OrderConfirmedEvent>
{
    private readonly INotificationSender _notificationSender;
    private readonly ILogger<OrderConfirmedConsumer> _logger;

    public OrderConfirmedConsumer(INotificationSender notificationSender, ILogger<OrderConfirmedConsumer> logger)
    {
        _notificationSender = notificationSender;
        _logger = logger;
    }

    public async Task HandleAsync(OrderConfirmedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing OrderConfirmedEvent in Notification Service for Order {OrderId}", @event.OrderId);
        
        var subject = $"Order Confirmed! Code: {@event.OrderId.ToString()[..8].ToUpper()}";
        var body = $"Dear Customer,\n\nYour order has been successfully placed and paid!\n" +
                   $"Order ID: {@event.OrderId}\n" +
                   $"Total Amount: ${@event.TotalAmount:F2}\n" +
                   $"Transaction Reference: {@event.TransactionRef}\n\n" +
                   $"Thank you for shopping with us!";

        await _notificationSender.SendAsync("CONFIRMATION", @event.CustomerId, subject, body);
    }
}

public class PaymentFailedConsumer : IEventConsumer<PaymentFailedEvent>
{
    private readonly INotificationSender _notificationSender;
    private readonly ILogger<PaymentFailedConsumer> _logger;

    public PaymentFailedConsumer(INotificationSender notificationSender, ILogger<PaymentFailedConsumer> logger)
    {
        _notificationSender = notificationSender;
        _logger = logger;
    }

    public async Task HandleAsync(PaymentFailedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing PaymentFailedEvent in Notification Service for Order {OrderId}", @event.OrderId);
        
        var subject = "Order Payment Failed";
        var body = $"Dear Customer,\n\nWe were unable to process the payment for your order.\n" +
                   $"Order ID: {@event.OrderId}\n" +
                   $"Total Amount: ${@event.Amount:F2}\n" +
                   $"Reason: {@event.Reason}\n\n" +
                   $"Please try placing your order again with a different payment method.";

        await _notificationSender.SendAsync("FAILURE", "UnknownCustomer", subject, body);
    }
}

public class StockReservationFailedConsumer : IEventConsumer<StockReservationFailedEvent>
{
    private readonly INotificationSender _notificationSender;
    private readonly ILogger<StockReservationFailedConsumer> _logger;

    public StockReservationFailedConsumer(INotificationSender notificationSender, ILogger<StockReservationFailedConsumer> logger)
    {
        _notificationSender = notificationSender;
        _logger = logger;
    }

    public async Task HandleAsync(StockReservationFailedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing StockReservationFailedEvent in Notification Service for Order {OrderId}", @event.OrderId);
        
        var subject = "Order Cancelled - Out of Stock";
        var body = $"Dear Customer,\n\nWe regret to inform you that your order has been cancelled.\n" +
                   $"Order ID: {@event.OrderId}\n" +
                   $"Reason: {@event.Reason}\n\n" +
                   $"The items are currently out of stock. We have released any pending authorization hold on your account.";

        await _notificationSender.SendAsync("WARNING", "UnknownCustomer", subject, body);
    }
}
