using UnlamStudy.Application.Dtos.Notifications;

namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>Consulta y gestión del centro de notificaciones del usuario.</summary>
public interface INotificationService
{
    Task<NotificationSummaryDto> GetSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(
        Guid userId,
        int take = 30,
        CancellationToken cancellationToken = default);

    Task MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
