using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.InventoryService.Data;
using OrderPlatform.InventoryService.Domain;

namespace OrderPlatform.InventoryService.EventHandlers;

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
        _logger.LogInformation("Processing PaymentFailedEvent (Compensating Stock Transaction) for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var reservations = await context.StockReservations
            .Where(r => r.OrderId == @event.OrderId && r.Status == ReservationStatus.Reserved)
            .ToListAsync(cancellationToken);

        if (!reservations.Any())
        {
            _logger.LogInformation("No active stock reservations found to release for Order {OrderId}.", @event.OrderId);
            return;
        }

        using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            foreach (var reservation in reservations)
            {
                var product = await context.Products.FirstOrDefaultAsync(p => p.Id == reservation.ProductId, cancellationToken);
                if (product != null)
                {
                    product.AvailableStock += reservation.Quantity;
                    product.ReservedStock -= reservation.Quantity;
                }

                reservation.Status = ReservationStatus.Released;
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Successfully released stock reservations for Order {OrderId}.", @event.OrderId);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Concurrency error releasing stock for Order {OrderId}. Retrying...", @event.OrderId);
            throw;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Failed to release stock reservations for Order {OrderId}.", @event.OrderId);
            throw;
        }
    }
}
