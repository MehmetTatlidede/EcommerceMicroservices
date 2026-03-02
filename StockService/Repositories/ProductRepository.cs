using Microsoft.EntityFrameworkCore;
using StockService.Data;
using StockService.Models;

namespace StockService.Repositories;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default);
    Task<List<Product>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(Product product, CancellationToken ct = default);
    Task<List<StockTransaction>> GetTransactionsByOrderIdAsync(Guid orderId, CancellationToken ct = default);
    Task AddTransactionAsync(StockTransaction transaction, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public class ProductRepository(StockDbContext context) : IProductRepository
{
    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await context.Products.Include(p => p.Transactions).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default)
        => await context.Products.FirstOrDefaultAsync(p => p.Sku == sku, ct);

    public async Task<List<Product>> GetAllAsync(CancellationToken ct = default)
        => await context.Products.OrderBy(p => p.Name).ToListAsync(ct);

    public async Task AddAsync(Product product, CancellationToken ct = default)
        => await context.Products.AddAsync(product, ct);

    public async Task<List<StockTransaction>> GetTransactionsByOrderIdAsync(Guid orderId, CancellationToken ct = default)
        => await context.StockTransactions
            .Where(t => t.OrderId == orderId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

    public async Task AddTransactionAsync(StockTransaction transaction, CancellationToken ct = default)
        => await context.StockTransactions.AddAsync(transaction, ct);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await context.SaveChangesAsync(ct);
}
