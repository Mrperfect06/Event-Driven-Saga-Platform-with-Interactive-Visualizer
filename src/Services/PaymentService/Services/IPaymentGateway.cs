namespace OrderPlatform.PaymentService.Services;

public record PaymentResult(bool Success, string TransactionRef, string? ErrorMessage = null);

public interface IPaymentGateway
{
    Task<PaymentResult> ProcessPaymentAsync(Guid orderId, decimal amount);
}
