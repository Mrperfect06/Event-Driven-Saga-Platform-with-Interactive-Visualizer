using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.OrderService.Data;
using OrderPlatform.OrderService.Domain;

namespace OrderPlatform.OrderService.EventHandlers;

public class PaymentFailedHandler : IEventConsumer<PaymentFailedEvent>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PaymentFailedHandler> _logger;

    public PaymentFailedHandler(
        IServiceProvider serviceProvider,
        ILogger<PaymentFailedHandler> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task HandleAsync(PaymentFailedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing PaymentFailed event for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == @event.OrderId, cancellationToken);
        if (order == null)
        {
            _logger.LogWarning("Order {OrderId} not found for payment failure notification.", @event.OrderId);
            return;
        }

        order.Fail(@event.Reason);
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} status updated to Failed due to payment failure.", order.Id);
    }
}
