using OrderPlatform.NotificationService.Services;

namespace OrderPlatform.NotificationService.Services;

public class ConsoleNotificationSender : INotificationSender
{
    private readonly ILogger<ConsoleNotificationSender> _logger;

    public ConsoleNotificationSender(ILogger<ConsoleNotificationSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string type, string customerId, string subject, string body)
    {
        var border = new string('═', 60);
        
        Console.ForegroundColor = type.ToUpper() switch
        {
            "CONFIRMATION" => ConsoleColor.Green,
            "FAILURE" => ConsoleColor.Red,
            "WARNING" => ConsoleColor.Yellow,
            _ => ConsoleColor.Cyan
        };

        Console.WriteLine();
        Console.WriteLine($"╔{border}╗");
        Console.WriteLine($"║            🔔  NOTFICATION DISPATCHED ({type})               ║");
        Console.WriteLine($"╠{border}╣");
        Console.WriteLine($"║ Recipient Customer: {customerId,-40} ║");
        Console.WriteLine($"║ Subject: {subject,-51} ║");
        Console.WriteLine($"║                                                            ║");
        
        // Wrap and print body
        var lines = body.Split('\n');
        foreach (var line in lines)
        {
            if (line.Length <= 56)
            {
                Console.WriteLine($"║ {line,-58} ║");
            }
            else
            {
                var chunk = line;
                while (chunk.Length > 56)
                {
                    Console.WriteLine($"║ {chunk[..56],-58} ║");
                    chunk = chunk[56..];
                }
                Console.WriteLine($"║ {chunk,-58} ║");
            }
        }
        
        Console.WriteLine($"╚{border}╝");
        Console.WriteLine();
        Console.ResetColor();

        _logger.LogInformation("Notification of type {Type} successfully dispatched to Customer {CustomerId}", type, customerId);
        return Task.CompletedTask;
    }
}
