namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>
/// Cuenta de forma agregada los aportes creados por un usuario en una ventana de tiempo.
/// La usan los servicios de altas para aplicar una cuota diaria compartida entre tipos.
/// </summary>
public interface IContributionQuotaRepository
{
    Task<int> CountContributionsSinceAsync(
        Guid userId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default);
}
