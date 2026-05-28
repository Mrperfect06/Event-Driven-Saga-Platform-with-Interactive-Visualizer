using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.InventoryService.Data;
using OrderPlatform.InventoryService.Domain;

namespace OrderPlatform.InventoryService.EventHandlers;

public class OrderCreatedHandler : IEventConsumer<OrderCreatedEvent>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IEventProducer _eventProducer;
    private readonly ILogger<OrderCreatedHandler> _logger;

    public OrderCreatedHandler(
        IServiceProvider serviceProvider,
        IEventProducer eventProducer,
        ILogger<OrderCreatedHandler> logger)
    {
        _serviceProvider = serviceProvider;
        _eventProducer = eventProducer;
        _logger = logger;
    }

    public async Task HandleAsync(OrderCreatedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing OrderCreatedEvent for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        // Check if we've already processed this order
        var existingReservations = await context.StockReservations
            .AnyAsync(r => r.OrderId == @event.OrderId, cancellationToken);

        if (existingReservations)
        {
            _logger.LogInformation("Order {OrderId} already has stock reservations. Skipping.", @event.OrderId);
            return;
        }

        using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var isAllAvailable = true;
            var outOfStockReason = "";
            var reservations = new List<StockReservation>();

            foreach (var item in @event.Items)
            {
                var product = await context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId, cancellationToken);

                if (product == null)
                {
                    isAllAvailable = false;
                    outOfStockReason = $"Product {item.ProductName} ({item.ProductId}) not found.";
                    break;
                }

                if (product.AvailableStock < item.Quantity)
                {
                    isAllAvailable = false;
                    outOfStockReason = $"Insufficient stock for {item.ProductName}. Available: {product.AvailableStock}, Requested: {item.Quantity}.";
                    break;
                }

                // Dedup stock
                product.AvailableStock -= item.Quantity;
                product.ReservedStock += item.Quantity;

                reservations.Add(new StockReservation
                {
                    Id = Guid.NewGuid(),
                    OrderId = @event.OrderId,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    Status = ReservationStatus.Reserved,
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (isAllAvailable)
            {
                context.StockReservations.AddRange(reservations);
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation("Stock successfully reserved for Order {OrderId}. Publishing StockReservedEvent.", @event.OrderId);

                var stockReservedEvent = new StockReservedEvent
                {
                    OrderId = @event.OrderId,
                    CustomerId = @event.CustomerId,
                    TotalAmount = @event.TotalAmount,
                    CorrelationId = @event.CorrelationId
                };

                await _eventProducer.PublishAsync(Topics.InventoryEvents, stockReservedEvent, @event.OrderId.ToString(), cancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogWarning("Stock reservation failed for Order {OrderId}. Reason: {Reason}", @event.OrderId, outOfStockReason);

                var reservationFailedEvent = new StockReservationFailedEvent
                {
                    OrderId = @event.OrderId,
                    Reason = outOfStockReason,
                    CorrelationId = @event.CorrelationId
                };

                await _eventProducer.PublishAsync(Topics.InventoryEvents, reservationFailedEvent, @event.OrderId.ToString(), cancellationToken);
            }
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Concurrency error occurred while reserving stock for Order {OrderId}. Retrying will occur.", @event.OrderId);
            throw; // Re-throw to trigger Kafka consumer retry mechanism
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Unexpected error reserving stock for Order {OrderId}.", @event.OrderId);
            throw;
        }
    }
}
