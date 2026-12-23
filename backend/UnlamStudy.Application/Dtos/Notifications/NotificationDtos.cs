using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Application.Dtos.Notifications;

/// <summary>Contadores livianos para mostrar insignias de notificaciones en la barra superior.</summary>
public record NotificationSummaryDto(
    int UnreadCount,
    int PendingFriendRequestsCount);

/// <summary>Notificación visible para el usuario autenticado.</summary>
public record NotificationDto(
    Guid Id,
    NotificationType Type,
    Guid? ActorUserId,
    string? ActorFullName,
    Guid? ReferenceId,
    string Title,
    string Message,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt,
    FriendshipStatus? FriendRequestStatus);
