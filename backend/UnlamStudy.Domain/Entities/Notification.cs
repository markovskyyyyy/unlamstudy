using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Entities;

/// <summary>
/// Notificación persistente para avisar a un usuario sobre eventos relevantes
/// (por ejemplo, una invitación de amistad recibida o aceptada).
/// </summary>
public class Notification
{
    public const int MaxTitleLength = 150;
    public const int MaxMessageLength = 500;

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public NotificationType Type { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public bool IsRead { get; private set; }

    public DateTime? ReadAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    // Constructor requerido por EF Core.
    private Notification()
    {
    }

    public Notification(
        Guid id,
        Guid userId,
        NotificationType type,
        string title,
        string message,
        Guid? actorUserId = null,
        Guid? referenceId = null,
        DateTime? createdAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El Id de la notificación no puede ser un Guid vacío.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("El Id del usuario destinatario no puede ser un Guid vacío.");
        }

        if (actorUserId == Guid.Empty)
        {
            throw new DomainException("El Id del usuario origen no puede ser un Guid vacío.");
        }

        if (referenceId == Guid.Empty)
        {
            throw new DomainException("El Id de referencia no puede ser un Guid vacío.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("El título de la notificación es obligatorio.");
        }

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > MaxTitleLength)
        {
            throw new DomainException(
                $"El título de la notificación no puede superar los {MaxTitleLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new DomainException("El mensaje de la notificación es obligatorio.");
        }

        var trimmedMessage = message.Trim();
        if (trimmedMessage.Length > MaxMessageLength)
        {
            throw new DomainException(
                $"El mensaje de la notificación no puede superar los {MaxMessageLength} caracteres.");
        }

        Id = id;
        UserId = userId;
        Type = type;
        Title = trimmedTitle;
        Message = trimmedMessage;
        ActorUserId = actorUserId;
        ReferenceId = referenceId;
        IsRead = false;
        CreatedAt = NormalizeUtc(createdAt ?? DateTime.UtcNow);
    }

    /// <summary>Marca la notificación como leída de forma idempotente.</summary>
    public void MarkAsRead(DateTime? readAt = null)
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAt = NormalizeUtc(readAt ?? DateTime.UtcNow);
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
