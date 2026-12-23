using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class NotificationRepository : INotificationRepository
{
    private readonly ApplicationDbContext _context;

    public NotificationRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Notifications.FirstOrDefaultAsync(notification => notification.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Notification>> GetByUserAsync(
        Guid userId,
        int take,
        CancellationToken cancellationToken = default) =>
        await _context.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Notification>> GetUnreadByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await _context.Notifications
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Notification>> GetByReferenceAsync(
        Guid referenceId,
        NotificationType type,
        CancellationToken cancellationToken = default) =>
        await _context.Notifications
            .Where(notification => notification.ReferenceId == referenceId && notification.Type == type)
            .ToListAsync(cancellationToken);

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _context.Notifications.CountAsync(
            notification => notification.UserId == userId && !notification.IsRead,
            cancellationToken);

    public async Task AddAsync(Notification notification, CancellationToken cancellationToken = default) =>
        await _context.Notifications.AddAsync(notification, cancellationToken);

    public void Update(Notification notification) => _context.Notifications.Update(notification);

    public void RemoveRange(IEnumerable<Notification> notifications) =>
        _context.Notifications.RemoveRange(notifications);
}
