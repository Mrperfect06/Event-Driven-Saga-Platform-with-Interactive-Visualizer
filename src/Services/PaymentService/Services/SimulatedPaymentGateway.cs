namespace OrderPlatform.PaymentService.Services;

public class SimulatedPaymentGateway : IPaymentGateway
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SimulatedPaymentGateway> _logger;

    public SimulatedPaymentGateway(IConfiguration configuration, ILogger<SimulatedPaymentGateway> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<PaymentResult> ProcessPaymentAsync(Guid orderId, decimal amount)
    {
        _logger.LogInformation("Contacting payment gateway for Order {OrderId} for amount {Amount}", orderId, amount);

        // Simulate network delay
        await Task.Delay(1500);

        var failureRate = _configuration.GetValue<int>("PaymentSettings:FailureRatePercent", 20);
        var random = new Random();
        var roll = random.Next(1, 101);

        if (roll <= failureRate)
        {
            _logger.LogWarning("Payment failed on gateway for Order {OrderId} due to mock transaction rejection.", orderId);
            return new PaymentResult(false, string.Empty, "Insufficient funds or card declined.");
        }

        var txRef = $"TX-{Guid.NewGuid().ToString()[..8].ToUpper()}";
        _logger.LogInformation("Payment successful on gateway for Order {OrderId}. TxRef: {TxRef}", orderId, txRef);
        return new PaymentResult(true, txRef);
    }
}
