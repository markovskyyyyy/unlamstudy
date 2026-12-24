using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Entities;

/// <summary>
/// Desafío de un solo uso asociado a un código enviado por correo.
/// Nunca guarda el código en claro: solo su hash HMAC.
/// </summary>
public class AuthChallenge
{
    public const int MaxEmailLength = 150;
    public const int MaxCodeHashLength = 128;
    public const int MaxFullNameLength = 200;
    public const int MaxPasswordHashLength = 255;
    public const int MaxIpAddressLength = 45;

    public string Id { get; private set; } = string.Empty;

    public AuthChallengePurpose Purpose { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public Guid? UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    /// <summary>Solo se completa en desafíos de registro, hasta verificar el correo.</summary>
    public string? PasswordHash { get; private set; }

    /// <summary>Solo se completa en desafíos de registro, hasta verificar el correo.</summary>
    public string? FullName { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime LastSentAt { get; private set; }

    public int AttemptCount { get; private set; }

    public int MaxAttempts { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>
    /// Token de concurrencia mapeado por Npgsql a la columna de sistema <c>xmin</c>.
    /// Cambia en cada actualización de la fila y evita pisar intentos/consumos concurrentes.
    /// </summary>
    public uint RowVersion { get; private set; }

    // Constructor requerido por EF Core.
    private AuthChallenge()
    {
    }

    public AuthChallenge(
        string id,
        AuthChallengePurpose purpose,
        string email,
        string codeHash,
        DateTime createdAt,
        DateTime expiresAt,
        int maxAttempts,
        Guid? userId = null,
        string? passwordHash = null,
        string? fullName = null,
        string? ipAddress = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new DomainException("El identificador del desafío es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(codeHash))
        {
            throw new DomainException("El hash del código es obligatorio.");
        }

        if (expiresAt <= createdAt)
        {
            throw new DomainException("La expiración del código debe ser posterior a su creación.");
        }

        if (maxAttempts <= 0)
        {
            throw new DomainException("La cantidad máxima de intentos debe ser mayor a cero.");
        }

        if (purpose == AuthChallengePurpose.Registration &&
            (string.IsNullOrWhiteSpace(passwordHash) || string.IsNullOrWhiteSpace(fullName)))
        {
            throw new DomainException("El registro necesita los datos de la cuenta pendiente.");
        }

        Id = id.Trim();
        Purpose = purpose;
        Email = User.NormalizeInstitutionalEmail(email);
        CodeHash = codeHash.Trim();
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        LastSentAt = createdAt;
        MaxAttempts = maxAttempts;
        UserId = userId;
        PasswordHash = passwordHash;
        FullName = fullName?.Trim();
        IpAddress = NormalizeIpAddress(ipAddress);
    }

    public bool IsConsumed => ConsumedAt.HasValue;

    public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;

    public bool CanAttempt(DateTime utcNow) =>
        !IsConsumed && !IsExpired(utcNow) && AttemptCount < MaxAttempts;

    public void RegisterFailedAttempt()
    {
        if (IsConsumed)
        {
            throw new DomainException("El código ya fue utilizado.");
        }

        AttemptCount++;
    }

    public void Consume(DateTime utcNow)
    {
        if (IsConsumed)
        {
            throw new DomainException("El código ya fue utilizado.");
        }

        ConsumedAt = utcNow;
    }

    /// <summary>Genera un código nuevo conservando el mismo desafío.</summary>
    public void RotateCode(string codeHash, DateTime utcNow, DateTime expiresAt)
    {
        if (string.IsNullOrWhiteSpace(codeHash))
        {
            throw new DomainException("El hash del código es obligatorio.");
        }

        if (IsConsumed)
        {
            throw new DomainException("No se puede reenviar un código ya utilizado.");
        }

        if (expiresAt <= utcNow)
        {
            throw new DomainException("La expiración del código debe ser posterior a su creación.");
        }

        CodeHash = codeHash.Trim();
        ExpiresAt = expiresAt;
        LastSentAt = utcNow;
        AttemptCount = 0;
    }

    public void UpdateIpAddress(string? ipAddress) => IpAddress = NormalizeIpAddress(ipAddress);

    private static string? NormalizeIpAddress(string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return null;
        }

        var trimmed = ipAddress.Trim();
        return trimmed.Length <= MaxIpAddressLength ? trimmed : trimmed[..MaxIpAddressLength];
    }
}
