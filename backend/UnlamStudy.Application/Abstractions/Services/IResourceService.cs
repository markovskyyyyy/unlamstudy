using UnlamStudy.Application.Dtos.Resources;

namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>Casos de uso sobre recursos de estudio y su moderación.</summary>
public interface IResourceService
{
    Task<ResourceDto> CreateResourceAsync(CreateResourceDto request, Guid uploadedById, CancellationToken cancellationToken = default);

    /// <summary>Aprueba un recurso; el revisor no puede ser su propio autor.</summary>
    Task<ResourceDto> ApproveResourceAsync(
        Guid resourceId,
        Guid reviewerId,
        CancellationToken cancellationToken = default);

    Task<ResourceDto> RejectResourceAsync(Guid resourceId, CancellationToken cancellationToken = default);

    /// <summary>Rechaza el recurso dejando un motivo visible para su autor.</summary>
    Task<ResourceDto> RejectResourceAsync(
        Guid resourceId,
        string? reason,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ResourceDto>> GetApprovedResourcesByUnitAsync(Guid unitId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ResourceDto>> GetPendingResourcesAsync(CancellationToken cancellationToken = default);
}
