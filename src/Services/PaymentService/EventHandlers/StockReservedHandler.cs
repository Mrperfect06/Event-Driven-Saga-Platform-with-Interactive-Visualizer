using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.PaymentService.Data;
using OrderPlatform.PaymentService.Domain;
using OrderPlatform.PaymentService.Services;
using Polly;

namespace OrderPlatform.PaymentService.EventHandlers;

public class StockReservedHandler : IEventConsumer<StockReservedEvent>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IEventProducer _eventProducer;
    private readonly ILogger<StockReservedHandler> _logger;

    public StockReservedHandler(
        IServiceProvider serviceProvider,
        IPaymentGateway paymentGateway,
        IEventProducer eventProducer,
        ILogger<StockReservedHandler> logger)
    {
        _serviceProvider = serviceProvider;
        _paymentGateway = paymentGateway;
        _eventProducer = eventProducer;
        _logger = logger;
    }

    public async Task HandleAsync(StockReservedEvent @event, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing StockReservedEvent for Order {OrderId}", @event.OrderId);

        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        // IDEMPOTENCY: Check if payment already exists for this Order
        var existingPayment = await context.Payments.FirstOrDefaultAsync(p => p.OrderId == @event.OrderId, cancellationToken);
        if (existingPayment != null)
        {
            _logger.LogWarning("Payment for Order {OrderId} has already been processed or is pending. Skipping.", @event.OrderId);
            return;
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = @event.OrderId,
            Amount = @event.TotalAmount,
            Status = PaymentStatus.Processing,
            CreatedAt = DateTime.UtcNow
        };

        context.Payments.Add(payment);
        await context.SaveChangesAsync(cancellationToken);

        // Polly Resilience Pipeline - Retry 3 times for simulated gateway transient errors
        var pipeline = new ResiliencePipelineBuilder<PaymentResult>()
            .AddRetry(new Polly.Retry.RetryStrategyOptions<PaymentResult>
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                ShouldHandle = new PredicateBuilder<PaymentResult>().HandleResult(res => !res.Success && res.ErrorMessage == "Transient Network Error")
            })
            .Build();

        PaymentResult result;
        try
        {
            result = await pipeline.ExecuteAsync(async state => 
                await _paymentGateway.ProcessPaymentAsync(@event.OrderId, @event.TotalAmount), cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Severe exception calling payment gateway for Order {OrderId}", @event.OrderId);
            result = new PaymentResult(false, string.Empty, "Gateway connection exception.");
        }

        if (result.Success)
        {
            payment.Status = PaymentStatus.Completed;
            payment.TransactionRef = result.TransactionRef;
            payment.ProcessedAt = DateTime.UtcNow;

            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Payment completed successfully for Order {OrderId}. Publishing PaymentCompletedEvent.", @event.OrderId);

            var completedEvent = new PaymentCompletedEvent
            {
                OrderId = @event.OrderId,
                TransactionRef = result.TransactionRef,
                Amount = @event.TotalAmount,
                PaidAt = payment.ProcessedAt.Value,
                CorrelationId = @event.CorrelationId
            };

            await _eventProducer.PublishAsync(Topics.PaymentEvents, completedEvent, @event.OrderId.ToString(), cancellationToken);
        }
        else
        {
            payment.Status = PaymentStatus.Failed;
            payment.ProcessedAt = DateTime.UtcNow;

            await context.SaveChangesAsync(cancellationToken);

            _logger.LogWarning("Payment failed for Order {OrderId}. Publishing PaymentFailedEvent.", @event.OrderId);

            var failedEvent = new PaymentFailedEvent
            {
                OrderId = @event.OrderId,
                Reason = result.ErrorMessage ?? "Rejected by gateway.",
                Amount = @event.TotalAmount,
                CorrelationId = @event.CorrelationId
            };

            await _eventProducer.PublishAsync(Topics.PaymentEvents, failedEvent, @event.OrderId.ToString(), cancellationToken);
        }
    }
}
