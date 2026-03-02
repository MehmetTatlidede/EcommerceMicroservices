using OrderService.DTOs;
using OrderService.Messaging;
using OrderService.Models;
using OrderService.Repositories;
using Shared.Events;

namespace OrderService.Services;

public interface IOrderService
{
    Task<OrderResponse> CreateOrderAsync(CreateOrderRequest request, CancellationToken ct = default);
    Task<OrderResponse?> GetOrderAsync(Guid id, CancellationToken ct = default);
    Task<List<OrderResponse>> GetCustomerOrdersAsync(Guid customerId, CancellationToken ct = default);
    Task<List<OrderResponse>> GetAllOrdersAsync(CancellationToken ct = default);
}

public class OrderService(
    IOrderRepository repository,
    IOrderEventPublisher publisher,
    ILogger<OrderService> logger) : IOrderService
{
    public async Task<OrderResponse> CreateOrderAsync(CreateOrderRequest request, CancellationToken ct = default)
    {
        var order = new Order
        {
            CustomerId = request.CustomerId,
            CustomerEmail = request.CustomerEmail,
            CustomerPhone = request.CustomerPhone,
            CustomerName = request.CustomerName,
            Status = OrderStatus.Pending,
            Items = request.Items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        order.TotalAmount = order.Items.Sum(i => i.Quantity * i.UnitPrice);

        await repository.AddAsync(order, ct);
        await repository.SaveChangesAsync(ct);

        logger.LogInformation("Sipariş oluşturuldu. OrderId: {OrderId}, Customer: {Email}, Tutar: {Amount:C}",
            order.Id, order.CustomerEmail, order.TotalAmount);

        // RabbitMQ'ya event yayınla
        var orderEvent = new OrderCreatedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            CustomerEmail = order.CustomerEmail,
            CustomerPhone = order.CustomerPhone,
            CustomerName = order.CustomerName,
            TotalAmount = order.TotalAmount,
            CreatedAt = order.CreatedAt,
            Items = order.Items.Select(i => new OrderItemEvent
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        publisher.PublishOrderCreated(orderEvent);

        return MapToResponse(order);
    }

    public async Task<OrderResponse?> GetOrderAsync(Guid id, CancellationToken ct = default)
    {
        var order = await repository.GetByIdAsync(id, ct);
        return order is null ? null : MapToResponse(order);
    }

    public async Task<List<OrderResponse>> GetCustomerOrdersAsync(Guid customerId, CancellationToken ct = default)
    {
        var orders = await repository.GetByCustomerIdAsync(customerId, ct);
        return orders.Select(MapToResponse).ToList();
    }

    public async Task<List<OrderResponse>> GetAllOrdersAsync(CancellationToken ct = default)
    {
        var orders = await repository.GetAllAsync(ct);
        return orders.Select(MapToResponse).ToList();
    }

    private static OrderResponse MapToResponse(Order order) => new(
        order.Id,
        order.CustomerId,
        order.CustomerEmail,
        order.CustomerName,
        order.Status.ToString(),
        order.TotalAmount,
        order.CreatedAt,
        order.Items.Select(i => new OrderItemResponse(
            i.Id, i.ProductId, i.ProductName, i.Quantity, i.UnitPrice, i.TotalPrice
        )).ToList()
    );
}
