using Microsoft.EntityFrameworkCore;
using NotificationService.Data;
using NotificationService.Models;

namespace NotificationService.Repositories;

public interface INotificationRepository
{
    Task AddAsync(NotificationLog log, CancellationToken ct = default);
    Task<List<NotificationLog>> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);
    Task<List<NotificationLog>> GetAllAsync(CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public class NotificationRepository(NotificationDbContext context) : INotificationRepository
{
    public async Task AddAsync(NotificationLog log, CancellationToken ct = default)
        => await context.NotificationLogs.AddAsync(log, ct);

    public async Task<List<NotificationLog>> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default)
        => await context.NotificationLogs
            .Where(n => n.OrderId == orderId)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

    public async Task<List<NotificationLog>> GetAllAsync(CancellationToken ct = default)
        => await context.NotificationLogs
            .OrderByDescending(n => n.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await context.SaveChangesAsync(ct);
}
