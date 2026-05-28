using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OrderPlatform.Common.Events;
using OrderPlatform.EventBus.Extensions;
using OrderPlatform.NotificationService.Consumers;
using OrderPlatform.NotificationService.Services;

var builder = Host.CreateApplicationBuilder(args);

// Register Notification Sender
builder.Services.AddSingleton<INotificationSender, ConsoleNotificationSender>();

// Register Kafka EventBus
builder.Services.AddKafkaEventBus(options =>
{
    options.BootstrapServers = builder.Configuration["Kafka:BootstrapServers"] ?? "localhost:9092";
    options.GroupId = "notification-service-group";
});

// Register Consumers
builder.Services.AddKafkaConsumer<OrderConfirmedEvent, OrderConfirmedConsumer>(Topics.OrderEvents);
builder.Services.AddKafkaConsumer<PaymentFailedEvent, PaymentFailedConsumer>(Topics.PaymentEvents);
builder.Services.AddKafkaConsumer<StockReservationFailedEvent, StockReservationFailedConsumer>(Topics.InventoryEvents);

// OpenTelemetry Configuration
var resourceBuilder = ResourceBuilder.CreateDefault().AddService("NotificationService");
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .SetResourceBuilder(resourceBuilder)
        .AddHttpClientInstrumentation()
        .AddSource("Confluent.Kafka")
        .AddOtlpExporter(opt =>
        {
            opt.Endpoint = new Uri(builder.Configuration["Otel:Endpoint"] ?? "http://otel-collector:4317");
        }))
    .WithMetrics(metrics => metrics
        .SetResourceBuilder(resourceBuilder)
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter(opt =>
        {
            opt.Endpoint = new Uri(builder.Configuration["Otel:Endpoint"] ?? "http://otel-collector:4317");
        }));

var host = builder.Build();
host.Run();
