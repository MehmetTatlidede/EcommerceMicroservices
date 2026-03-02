namespace Shared.Events;

public record OrderCreatedEvent
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public string CustomerEmail { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public decimal TotalAmount { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<OrderItemEvent> Items { get; init; } = [];
}

public record OrderItemEvent
{
    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
}

public record StockDeductedEvent
{
    public Guid OrderId { get; init; }
    public bool Success { get; init; }
    public string? FailureReason { get; init; }
    public DateTime ProcessedAt { get; init; }
}

public static class RabbitMQConstants
{
    public const string OrderExchange = "order.exchange";
    public const string StockQueue = "stock.queue";
    public const string NotificationQueue = "notification.queue";
    public const string StockRoutingKey = "order.stock";
    public const string NotificationRoutingKey = "order.notify";
    public const string DeadLetterExchange = "dlx.exchange";
    public const string StockDlq = "stock.dlq";
    public const string NotificationDlq = "notification.dlq";
}
