using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Resources;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IResourceService" />
public class ResourceService : IResourceService
{
    /// <summary>Puntos de reputación otorgados al autor de un recurso aprobado.</summary>
    public const int ReputationPointsPerApprovedResource = 10;

    private readonly IResourceRepository _resourceRepository;
    private readonly ISubjectRepository _subjectRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContributionQuotaService _contributionQuotaService;

    public ResourceService(
        IResourceRepository resourceRepository,
        ISubjectRepository subjectRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IContributionQuotaService contributionQuotaService)
    {
        _resourceRepository = resourceRepository ?? throw new ArgumentNullException(nameof(resourceRepository));
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _contributionQuotaService = contributionQuotaService
            ?? throw new ArgumentNullException(nameof(contributionQuotaService));
    }

    public async Task<ResourceDto> CreateResourceAsync(
        CreateResourceDto request,
        Guid uploadedById,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var unit = await _subjectRepository.GetUnitAsync(request.UnitId, cancellationToken)
            ?? throw new DomainException("La unidad seleccionada no existe.");

        // Evita cargar dos veces el mismo enlace en la misma unidad.
        var existing = await _resourceRepository.GetByUnitAsync(request.UnitId, cancellationToken);
        var normalizedUrl = (request.Url ?? string.Empty).Trim();
        if (existing.Any(item =>
                string.Equals(item.Url, normalizedUrl, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException("Ya existe un recurso con ese enlace en la unidad seleccionada.");
        }

        var resource = new Resource(
            Guid.NewGuid(),
            unit.Id,
            request.Title,
            normalizedUrl,
            request.ResourceType,
            uploadedById);

        await _contributionQuotaService.EnsureCanContributeAsync(uploadedById, cancellationToken);

        await _resourceRepository.AddAsync(resource, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ResourceMapping.ToDto(resource);
    }

    /// <summary>Aprueba un recurso; el revisor no puede ser su propio autor.</summary>
    public async Task<ResourceDto> ApproveResourceAsync(
        Guid resourceId,
        Guid reviewerId,
        CancellationToken cancellationToken = default)
    {
        if (reviewerId == Guid.Empty)
        {
            throw new DomainException("La aprobación debe indicar quién la revisó.");
        }

        var resource = await GetResourceOrThrowAsync(resourceId, cancellationToken);

        if (resource.UploadedById == reviewerId)
        {
            throw new DomainException("No podés aprobar tu propio recurso.");
        }

        // Lanza DomainException si ya estaba aprobado, evitando duplicar reputación.
        resource.Approve();

        var uploader = await _userRepository.GetByIdAsync(resource.UploadedById, cancellationToken);
        uploader?.AddReputationPoints(ReputationPointsPerApprovedResource);

        _resourceRepository.Update(resource);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ResourceMapping.ToDto(resource);
    }

    public Task<ResourceDto> RejectResourceAsync(Guid resourceId, CancellationToken cancellationToken = default) =>
        RejectResourceAsync(resourceId, null, cancellationToken);

    public async Task<ResourceDto> RejectResourceAsync(
        Guid resourceId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var resource = await GetResourceOrThrowAsync(resourceId, cancellationToken);

        resource.Reject(reason);

        _resourceRepository.Update(resource);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ResourceMapping.ToDto(resource);
    }

    public async Task<IReadOnlyList<ResourceDto>> GetApprovedResourcesByUnitAsync(
        Guid unitId,
        CancellationToken cancellationToken = default)
    {
        var resources = await _resourceRepository.GetByUnitAsync(unitId, cancellationToken);

        return resources
            .Where(r => r.Status == ResourceStatus.Approved)
            .Select(ResourceMapping.ToDto)
            .ToList();
    }

    public async Task<IReadOnlyList<ResourceDto>> GetPendingResourcesAsync(CancellationToken cancellationToken = default)
    {
        var resources = await _resourceRepository.GetByStatusAsync(ResourceStatus.Pending, cancellationToken);

        return resources.Select(ResourceMapping.ToDto).ToList();
    }

    private async Task<Resource> GetResourceOrThrowAsync(Guid resourceId, CancellationToken cancellationToken)
    {
        var resource = await _resourceRepository.GetByIdAsync(resourceId, cancellationToken);

        return resource ?? throw new KeyNotFoundException($"No se encontró el recurso con Id '{resourceId}'.");
    }
}
