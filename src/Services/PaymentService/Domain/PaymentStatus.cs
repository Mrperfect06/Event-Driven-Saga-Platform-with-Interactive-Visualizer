namespace OrderPlatform.PaymentService.Domain;

public enum PaymentStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
    Refunded
}
