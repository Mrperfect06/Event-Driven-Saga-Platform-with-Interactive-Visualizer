using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderPlatform.Common.Events;
using OrderPlatform.Common.Models;
using OrderPlatform.EventBus.Abstractions;
using OrderPlatform.OrderService.Data;
using OrderPlatform.OrderService.Domain;

namespace OrderPlatform.OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _context;
    private readonly IEventProducer _eventProducer;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(
        OrderDbContext context,
        IEventProducer eventProducer,
        ILogger<OrdersController> logger)
    {
        _context = context;
        _eventProducer = eventProducer;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
    {
        if (request == null || !request.Items.Any())
        {
            return BadRequest("Order must contain at least one item.");
        }

        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? Guid.NewGuid().ToString();

        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            TotalAmount = request.Items.Sum(i => i.Quantity * i.UnitPrice),
            Items = request.Items.Select(i => new OrderItemEntity
            {
                Id = Guid.NewGuid(),
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Order {OrderId} created in Pending state. Publishing event.", order.Id);

        // Publish OrderCreatedEvent to Kafka
        var orderCreatedEvent = new OrderCreatedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            TotalAmount = order.TotalAmount,
            CorrelationId = correlationId,
            Items = request.Items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        await _eventProducer.PublishAsync(Topics.OrderEvents, orderCreatedEvent, order.Id.ToString());

        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, new OrderResponse(order));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetOrder(Guid id)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        return Ok(new OrderResponse(order));
    }

    [HttpGet]
    public async Task<IActionResult> GetOrders([FromQuery] string? customerId)
    {
        var query = _context.Orders.Include(o => o.Items).AsQueryable();

        if (!string.IsNullOrEmpty(customerId))
        {
            query = query.Where(o => o.CustomerId == customerId);
        }

        var orders = await query.ToListAsync();
        return Ok(orders.Select(o => new OrderResponse(o)));
    }
}

public record CreateOrderRequest(
    string CustomerId,
    List<OrderItemRequest> Items);

public record OrderItemRequest(
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice);

public class OrderResponse
{
    public Guid Id { get; init; }
    public string CustomerId { get; init; }
    public string Status { get; init; }
    public decimal TotalAmount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public List<OrderItemResponse> Items { get; init; }

    public OrderResponse(Order order)
    {
        Id = order.Id;
        CustomerId = order.CustomerId;
        Status = order.Status.ToString();
        TotalAmount = order.TotalAmount;
        CreatedAt = order.CreatedAt;
        UpdatedAt = order.UpdatedAt;
        Items = order.Items.Select(i => new OrderItemResponse
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice
        }).ToList();
    }
}

public class OrderItemResponse
{
    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal TotalPrice => Quantity * UnitPrice;
}
