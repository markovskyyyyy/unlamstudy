using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IContributionQuotaService" />
public class ContributionQuotaService : IContributionQuotaService
{
    /// <summary>Tope de aportes (apuntes, propuestas, exámenes, guías y temarios) por usuario en 24 horas.</summary>
    public const int MaxContributionsPerDay = 20;

    public const int RetryAfterSeconds = 3600;

    private readonly IContributionQuotaRepository _repository;
    private readonly TimeProvider _timeProvider;

    public ContributionQuotaService(
        IContributionQuotaRepository repository,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task EnsureCanContributeAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("El aporte debe indicar su autor.");
        }

        var since = _timeProvider.GetUtcNow().UtcDateTime.AddHours(-24);
        var count = await _repository.CountContributionsSinceAsync(userId, since, cancellationToken);

        if (count >= MaxContributionsPerDay)
        {
            throw new RateLimitException(
                $"Alcanzaste el límite de {MaxContributionsPerDay} aportes en 24 horas. " +
                "Probá nuevamente más tarde.",
                RetryAfterSeconds);
        }
    }
}
