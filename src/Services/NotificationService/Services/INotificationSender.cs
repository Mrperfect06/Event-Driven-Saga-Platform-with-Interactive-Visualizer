namespace OrderPlatform.NotificationService.Services;

public interface INotificationSender
{
    Task SendAsync(string type, string customerId, string subject, string body);
}
