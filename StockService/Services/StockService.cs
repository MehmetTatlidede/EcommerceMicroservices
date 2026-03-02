using Shared.Events;
using StockService.DTOs;
using StockService.Models;
using StockService.Repositories;

namespace StockService.Services;

public interface IStockService
{
    Task<bool> DeductStockAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct = default);
    Task<ProductResponse?> GetProductAsync(Guid id, CancellationToken ct = default);
    Task<List<ProductResponse>> GetAllProductsAsync(CancellationToken ct = default);
    Task<ProductResponse> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default);
    Task<bool> AddStockAsync(Guid productId, UpdateStockRequest request, CancellationToken ct = default);
}

public class StockService(IProductRepository repository, ILogger<StockService> logger) : IStockService
{
    public async Task<bool> DeductStockAsync(Guid orderId, List<OrderItemEvent> items, CancellationToken ct = default)
    {
        // Idempotency kontrolü: Bu sipariş daha önce işlendi mi?
        var existing = await repository.GetTransactionsByOrderIdAsync(orderId, ct);
        if (existing.Any())
        {
            logger.LogWarning("Sipariş zaten işlendi (idempotency). OrderId: {OrderId}", orderId);
            return true;
        }

        // Önce tüm ürünlerin stok yeterliliğini kontrol et
        foreach (var item in items)
        {
            var product = await repository.GetByIdAsync(item.ProductId, ct);
            if (product is null)
            {
                logger.LogError("Ürün bulunamadı. ProductId: {ProductId}", item.ProductId);
                return false;
            }
            if (product.AvailableQuantity < item.Quantity)
            {
                logger.LogWarning("Yetersiz stok. ProductId: {ProductId}, Mevcut: {Available}, İstenen: {Requested}",
                    item.ProductId, product.AvailableQuantity, item.Quantity);
                return false;
            }
        }

        // Stokları düş
        foreach (var item in items)
        {
            var product = await repository.GetByIdAsync(item.ProductId, ct);
            if (product is null) continue;

            var stockBefore = product.StockQuantity;
            product.StockQuantity -= item.Quantity;
            product.UpdatedAt = DateTime.UtcNow;

            var transaction = new StockTransaction
            {
                ProductId = product.Id,
                OrderId = orderId,
                Type = TransactionType.Deduction,
                Quantity = item.Quantity,
                StockBefore = stockBefore,
                StockAfter = product.StockQuantity,
                Note = $"Sipariş nedeniyle stok düşüldü. OrderId: {orderId}"
            };

            await repository.AddTransactionAsync(transaction, ct);
        }

        await repository.SaveChangesAsync(ct);
        logger.LogInformation("Stok başarıyla düşüldü. OrderId: {OrderId}, Ürün sayısı: {Count}",
            orderId, items.Count);
        return true;
    }

    public async Task<ProductResponse?> GetProductAsync(Guid id, CancellationToken ct = default)
    {
        var product = await repository.GetByIdAsync(id, ct);
        return product is null ? null : MapToResponse(product);
    }

    public async Task<List<ProductResponse>> GetAllProductsAsync(CancellationToken ct = default)
    {
        var products = await repository.GetAllAsync(ct);
        return products.Select(MapToResponse).ToList();
    }

    public async Task<ProductResponse> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        var product = new Product
        {
            Name = request.Name,
            Sku = request.Sku,
            Price = request.Price,
            StockQuantity = request.InitialStock
        };
        await repository.AddAsync(product, ct);
        await repository.SaveChangesAsync(ct);
        logger.LogInformation("Ürün oluşturuldu. ProductId: {ProductId}, SKU: {Sku}", product.Id, product.Sku);
        return MapToResponse(product);
    }

    public async Task<bool> AddStockAsync(Guid productId, UpdateStockRequest request, CancellationToken ct = default)
    {
        var product = await repository.GetByIdAsync(productId, ct);
        if (product is null) return false;

        var stockBefore = product.StockQuantity;
        product.StockQuantity += request.Quantity;
        product.UpdatedAt = DateTime.UtcNow;

        var transaction = new StockTransaction
        {
            ProductId = product.Id,
            Type = TransactionType.Addition,
            Quantity = request.Quantity,
            StockBefore = stockBefore,
            StockAfter = product.StockQuantity,
            Note = request.Note
        };

        await repository.AddTransactionAsync(transaction, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    private static ProductResponse MapToResponse(Product p) => new(
        p.Id, p.Name, p.Sku, p.Price, p.StockQuantity, p.ReservedQuantity, p.AvailableQuantity, p.CreatedAt);
}
