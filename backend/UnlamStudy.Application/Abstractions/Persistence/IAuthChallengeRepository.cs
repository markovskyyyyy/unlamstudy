using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Persistencia de desafíos OTP y registros de envío.</summary>
public interface IAuthChallengeRepository
{
    Task AddAsync(AuthChallenge challenge, CancellationToken cancellationToken = default);

    Task<AuthChallenge?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene el desafío bloqueando su fila (<c>SELECT ... FOR UPDATE</c>) hasta que
    /// termine la transacción activa. Debe llamarse dentro de una transacción.
    /// </summary>
    Task<AuthChallenge?> GetByIdForUpdateAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Serializa el cupo de envíos OTP por email e IP con locks transaccionales
    /// de PostgreSQL. Debe llamarse dentro de una transacción.
    /// </summary>
    Task LockOtpQuotaAsync(string email, string? ipAddress, CancellationToken cancellationToken = default);

    Task AddRequestLogAsync(OtpRequestLog log, CancellationToken cancellationToken = default);

    Task<int> CountRequestsByEmailSinceAsync(
        string email,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default);

    Task<int> CountRequestsByIpSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Elimina desafíos expirados hace más de <paramref name="cutoffUtc"/>.</summary>
    Task<int> DeleteExpiredAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);

    /// <summary>Elimina registros de envío anteriores a <paramref name="cutoffUtc"/>.</summary>
    Task<int> DeleteRequestLogsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}
