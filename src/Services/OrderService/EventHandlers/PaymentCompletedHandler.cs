using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.OrderService.Data;
using OrderPlatform.OrderService.Domain;

namespace OrderPlatform.OrderService.EventHandlers;

public class PaymentCompletedHandler : IEventConsumer<PaymentCompletedEvent>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IEventProducer _eventProducer;
    private readonly ILogger<PaymentCompletedHandler> _logger;

    public PaymentCompletedHandler(
        IServiceProvider serviceProvider,
        IEventProducer eventProducer,
        ILogger<PaymentCompletedHandler> logger)
    {
        _serviceProvider = serviceProvider;
        _eventProducer = eventProducer;
        _logger = logger;
    }

    public async Task HandleAsync(PaymentCompletedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing PaymentCompleted event for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == @event.OrderId, cancellationToken);
        if (order == null)
        {
            _logger.LogWarning("Order {OrderId} not found for payment completion notification.", @event.OrderId);
            return;
        }

        if (order.Status == OrderStatus.Confirmed)
        {
            _logger.LogInformation("Order {OrderId} is already Confirmed. Skipping processing.", order.Id);
            return;
        }

        order.Confirm();
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} status updated to Confirmed. Publishing OrderConfirmedEvent.", order.Id);

        // Publish final confirmation event for notification service
        var orderConfirmedEvent = new OrderConfirmedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            TotalAmount = order.TotalAmount,
            TransactionRef = @event.TransactionRef,
            CorrelationId = @event.CorrelationId
        };

        await _eventProducer.PublishAsync(Topics.OrderEvents, orderConfirmedEvent, order.Id.ToString(), cancellationToken);
    }
}
