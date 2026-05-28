using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.OrderService.Data;
using OrderPlatform.OrderService.Domain;

namespace OrderPlatform.OrderService.EventHandlers;

public class StockReservationFailedHandler : IEventConsumer<StockReservationFailedEvent>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<StockReservationFailedHandler> _logger;

    public StockReservationFailedHandler(
        IServiceProvider serviceProvider,
        ILogger<StockReservationFailedHandler> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task HandleAsync(StockReservationFailedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing StockReservationFailed event for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await context.Orders.FirstOrDefaultAsync(o => o.Id == @event.OrderId, cancellationToken);
        if (order == null)
        {
            _logger.LogWarning("Order {OrderId} not found for stock reservation failure notification.", @event.OrderId);
            return;
        }

        order.Cancel(@event.Reason);
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} status updated to Cancelled due to out-of-stock.", order.Id);
    }
}
