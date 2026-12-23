using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Entities;

/// <summary>
/// Relación de amistad (pendiente, aceptada o rechazada) entre dos estudiantes.
/// El par canónico (<see cref="LowUserId"/>, <see cref="HighUserId"/>) garantiza
/// que exista a lo sumo un registro activo por pareja sin importar quién envió la solicitud.
/// </summary>
public class Friendship
{
    public Guid Id { get; private set; }

    public Guid RequesterId { get; private set; }

    public Guid AddresseeId { get; private set; }

    public Guid LowUserId { get; private set; }

    public Guid HighUserId { get; private set; }

    public FriendshipStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? RespondedAt { get; private set; }

    public bool IsPending => Status == FriendshipStatus.Pending;

    public bool IsAccepted => Status == FriendshipStatus.Accepted;

    // Constructor requerido por EF Core.
    private Friendship()
    {
    }

    public Friendship(
        Guid id,
        Guid requesterId,
        Guid addresseeId,
        DateTime? createdAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El Id de la solicitud de amistad no puede ser un Guid vacío.");
        }

        ValidateParticipants(requesterId, addresseeId);

        var (lowUserId, highUserId) = OrderPair(requesterId, addresseeId);

        Id = id;
        RequesterId = requesterId;
        AddresseeId = addresseeId;
        LowUserId = lowUserId;
        HighUserId = highUserId;
        Status = FriendshipStatus.Pending;
        CreatedAt = NormalizeUtc(createdAt ?? DateTime.UtcNow);
    }

    /// <summary>
    /// Devuelve los dos identificadores ordenados de forma determinista para
    /// garantizar unicidad por par sin importar el sentido de la solicitud.
    /// </summary>
    public static (Guid LowUserId, Guid HighUserId) OrderPair(Guid firstUserId, Guid secondUserId) =>
        string.CompareOrdinal(firstUserId.ToString("D"), secondUserId.ToString("D")) < 0
            ? (firstUserId, secondUserId)
            : (secondUserId, firstUserId);

    /// <summary>Acepta la solicitud pendiente. Solo puede hacerlo el destinatario.</summary>
    public void Accept(Guid actingUserId, DateTime? respondedAt = null)
    {
        EnsureCanRespond(actingUserId, "aceptar");

        Status = FriendshipStatus.Accepted;
        RespondedAt = NormalizeUtc(respondedAt ?? DateTime.UtcNow);
    }

    /// <summary>Rechaza la solicitud pendiente. Solo puede hacerlo el destinatario.</summary>
    public void Reject(Guid actingUserId, DateTime? respondedAt = null)
    {
        EnsureCanRespond(actingUserId, "rechazar");

        Status = FriendshipStatus.Rejected;
        RespondedAt = NormalizeUtc(respondedAt ?? DateTime.UtcNow);
    }

    /// <summary>
    /// Reabre una solicitud previamente rechazada para permitir un nuevo intento
    /// entre los mismos dos usuarios.
    /// </summary>
    public void Reopen(Guid newRequesterId, Guid newAddresseeId, DateTime? createdAt = null)
    {
        ValidateParticipants(newRequesterId, newAddresseeId);

        var pair = OrderPair(newRequesterId, newAddresseeId);
        if (pair.LowUserId != LowUserId || pair.HighUserId != HighUserId)
        {
            throw new DomainException("Los usuarios no coinciden con la relación existente.");
        }

        if (Status != FriendshipStatus.Rejected)
        {
            throw new ConflictException("Solo se puede reenviar una solicitud que haya sido rechazada.");
        }

        RequesterId = newRequesterId;
        AddresseeId = newAddresseeId;
        Status = FriendshipStatus.Pending;
        CreatedAt = NormalizeUtc(createdAt ?? DateTime.UtcNow);
        RespondedAt = null;
    }

    /// <summary>Indica si el usuario participa en esta relación.</summary>
    public bool Involves(Guid userId) => RequesterId == userId || AddresseeId == userId;

    /// <summary>Devuelve el Id de la otra persona en la relación.</summary>
    public Guid GetOtherUserId(Guid userId)
    {
        if (userId == RequesterId)
        {
            return AddresseeId;
        }

        if (userId == AddresseeId)
        {
            return RequesterId;
        }

        throw new DomainException("El usuario no forma parte de esta relación de amistad.");
    }

    private void EnsureCanRespond(Guid actingUserId, string action)
    {
        if (actingUserId == Guid.Empty)
        {
            throw new DomainException("El Id del usuario no puede ser un Guid vacío.");
        }

        if (actingUserId != AddresseeId)
        {
            throw new ForbiddenException($"Solo el destinatario puede {action} esta solicitud de amistad.");
        }

        if (Status != FriendshipStatus.Pending)
        {
            throw new ConflictException("Esta solicitud de amistad ya fue respondida.");
        }
    }

    private static void ValidateParticipants(Guid requesterId, Guid addresseeId)
    {
        if (requesterId == Guid.Empty)
        {
            throw new DomainException("El Id del solicitante no puede ser un Guid vacío.");
        }

        if (addresseeId == Guid.Empty)
        {
            throw new DomainException("El Id del destinatario no puede ser un Guid vacío.");
        }

        if (requesterId == addresseeId)
        {
            throw new DomainException("No podés enviarte una solicitud de amistad a vos mismo.");
        }
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
