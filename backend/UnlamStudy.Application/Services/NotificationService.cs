using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Notifications;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="INotificationService" />
public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IFriendshipRepository _friendshipRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public NotificationService(
        INotificationRepository notificationRepository,
        IFriendshipRepository friendshipRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _notificationRepository = notificationRepository ?? throw new ArgumentNullException(nameof(notificationRepository));
        _friendshipRepository = friendshipRepository ?? throw new ArgumentNullException(nameof(friendshipRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<NotificationSummaryDto> GetSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var unreadCount = await _notificationRepository.CountUnreadAsync(userId, cancellationToken);
        var pendingFriendRequestsCount = await _friendshipRepository.CountPendingIncomingAsync(userId, cancellationToken);

        return new NotificationSummaryDto(unreadCount, pendingFriendRequestsCount);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(
        Guid userId,
        int take = 30,
        CancellationToken cancellationToken = default)
    {
        var clampedTake = Math.Clamp(take, 1, 50);
        var notifications = await _notificationRepository.GetByUserAsync(userId, clampedTake, cancellationToken);

        if (notifications.Count == 0)
        {
            return Array.Empty<NotificationDto>();
        }

        var actorIds = notifications
            .Where(item => item.ActorUserId.HasValue)
            .Select(item => item.ActorUserId!.Value)
            .Distinct()
            .ToList();

        var actorById = actorIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _userRepository.GetByIdsAsync(actorIds, cancellationToken))
                .ToDictionary(user => user.Id, user => user.FullName);

        var friendRequestIds = notifications
            .Where(item => item.Type == NotificationType.FriendRequestReceived && item.ReferenceId.HasValue)
            .Select(item => item.ReferenceId!.Value)
            .Distinct()
            .ToList();

        var friendshipById = friendRequestIds.Count == 0
            ? new Dictionary<Guid, FriendshipStatus>()
            : (await _friendshipRepository.GetByIdsAsync(friendRequestIds, cancellationToken))
                .ToDictionary(friendship => friendship.Id, friendship => friendship.Status);

        return notifications
            .Select(notification =>
            {
                var actorName = notification.ActorUserId.HasValue
                    ? actorById.GetValueOrDefault(notification.ActorUserId.Value)
                    : null;

                FriendshipStatus? requestStatus = null;
                if (notification.Type == NotificationType.FriendRequestReceived &&
                    notification.ReferenceId.HasValue &&
                    friendshipById.TryGetValue(notification.ReferenceId.Value, out var status))
                {
                    requestStatus = status;
                }

                return new NotificationDto(
                    notification.Id,
                    notification.Type,
                    notification.ActorUserId,
                    actorName,
                    notification.ReferenceId,
                    notification.Title,
                    notification.Message,
                    notification.IsRead,
                    notification.ReadAt,
                    notification.CreatedAt,
                    requestStatus);
            })
            .ToList();
    }

    public async Task MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _notificationRepository.GetByIdAsync(notificationId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la notificación solicitada.");

        if (notification.UserId != userId)
        {
            throw new ForbiddenException("No podés modificar una notificación de otro usuario.");
        }

        if (notification.IsRead)
        {
            return;
        }

        notification.MarkAsRead(_timeProvider.GetUtcNow().UtcDateTime);
        _notificationRepository.Update(notification);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var unread = await _notificationRepository.GetUnreadByUserAsync(userId, cancellationToken);
        if (unread.Count == 0)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var notification in unread)
        {
            notification.MarkAsRead(now);
            _notificationRepository.Update(notification);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
