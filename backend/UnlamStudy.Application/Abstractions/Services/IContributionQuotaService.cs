namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>
/// Aplica la cuota diaria compartida de aportes (apuntes, propuestas, exámenes y guías).
/// </summary>
public interface IContributionQuotaService
{
    Task EnsureCanContributeAsync(Guid userId, CancellationToken cancellationToken = default);
}
