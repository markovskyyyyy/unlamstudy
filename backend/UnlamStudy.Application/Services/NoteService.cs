using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Resources;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="INoteService" />
public class NoteService : INoteService
{
    /// <summary>Puntos de reputación por una edición de apunte aprobada.</summary>
    public const int ReputationPointsPerApprovedEdit = 5;

    /// <summary>Tope de aportes (apuntes nuevos + propuestas + exámenes + guías + temarios) por usuario en 24 horas.</summary>
    public const int MaxContributionsPerDay = ContributionQuotaService.MaxContributionsPerDay;

    private readonly IResourceRepository _resourceRepository;
    private readonly INoteEditProposalRepository _proposalRepository;
    private readonly ISubjectRepository _subjectRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IContributionQuotaService _contributionQuotaService;

    public NoteService(
        IResourceRepository resourceRepository,
        INoteEditProposalRepository proposalRepository,
        ISubjectRepository subjectRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IContributionQuotaService contributionQuotaService)
    {
        _resourceRepository = resourceRepository ?? throw new ArgumentNullException(nameof(resourceRepository));
        _proposalRepository = proposalRepository ?? throw new ArgumentNullException(nameof(proposalRepository));
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _contributionQuotaService = contributionQuotaService
            ?? throw new ArgumentNullException(nameof(contributionQuotaService));
    }

    public async Task<ResourceDto> CreateNoteAsync(
        CreateNoteDto request,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var unit = await _subjectRepository.GetUnitAsync(request.UnitId, cancellationToken)
            ?? throw new DomainException("La unidad seleccionada no existe.");

        await EnsureDailyContributionLimitAsync(authorId, cancellationToken);

        var note = Resource.CreateNote(
            Guid.NewGuid(),
            unit.Id,
            request.Title,
            request.Content,
            authorId);

        await _resourceRepository.AddAsync(note, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ResourceMapping.ToDto(note);
    }

    public async Task<ResourceDto> GetApprovedNoteAsync(
        Guid resourceId,
        CancellationToken cancellationToken = default)
    {
        var resource = await _resourceRepository.GetByIdAsync(resourceId, cancellationToken);

        if (resource is null || !resource.IsNote || !resource.IsApproved)
        {
            throw new KeyNotFoundException($"No se encontró el apunte con Id '{resourceId}'.");
        }

        return ResourceMapping.ToDto(resource);
    }

    public async Task<NoteEditProposalDto> CreateEditProposalAsync(
        Guid resourceId,
        CreateNoteEditProposalDto request,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resource = await _resourceRepository.GetByIdAsync(resourceId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el apunte con Id '{resourceId}'.");

        if (!resource.IsNote || !resource.IsApproved)
        {
            throw new DomainException("Solo se puede proponer una mejora sobre un apunte aprobado.");
        }

        var proposedTitle = (request.Title ?? string.Empty).Trim();
        var proposedContent = (request.Content ?? string.Empty).Trim();

        if (string.Equals(proposedTitle, resource.Title, StringComparison.Ordinal) &&
            string.Equals(proposedContent, resource.Content, StringComparison.Ordinal))
        {
            throw new DomainException(
                "La propuesta no introduce cambios respecto de la versión publicada.");
        }

        await EnsureDailyContributionLimitAsync(authorId, cancellationToken);

        var existing = await _proposalRepository.GetPendingByAuthorAndResourceAsync(
            authorId,
            resourceId,
            cancellationToken);

        if (existing is not null)
        {
            throw new DomainException(
                "Ya tenés una propuesta pendiente para este apunte. Esperá a que un moderador la revise.");
        }

        var proposal = new NoteEditProposal(
            Guid.NewGuid(),
            resourceId,
            authorId,
            proposedTitle,
            proposedContent,
            request.ChangeSummary,
            resource.Version);

        await _proposalRepository.AddAsync(proposal, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapProposalAsync(proposal, resource, cancellationToken);
    }

    public async Task<IReadOnlyList<NoteEditProposalDto>> GetPendingProposalsAsync(
        CancellationToken cancellationToken = default)
    {
        var proposals = await _proposalRepository.GetPendingAsync(cancellationToken);
        var result = new List<NoteEditProposalDto>(proposals.Count);

        foreach (var proposal in proposals)
        {
            var resource = await _resourceRepository.GetByIdAsync(proposal.ResourceId, cancellationToken);

            // Una propuesta huérfana o sobre un recurso que dejó de ser apunte no se muestra.
            if (resource is null || !resource.IsNote)
            {
                continue;
            }

            result.Add(await MapProposalAsync(proposal, resource, cancellationToken));
        }

        return result;
    }

    public async Task<NoteEditProposalDto> ApproveProposalAsync(
        Guid proposalId,
        Guid reviewerId,
        CancellationToken cancellationToken = default)
    {
        var proposal = await _proposalRepository.GetByIdAsync(proposalId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la propuesta con Id '{proposalId}'.");

        if (proposal.Status != NoteProposalStatus.Pending)
        {
            throw new DomainException("La propuesta ya fue revisada.");
        }

        if (proposal.AuthorId == reviewerId)
        {
            throw new DomainException("No podés aprobar tu propia propuesta de edición.");
        }

        var resource = await _resourceRepository.GetByIdAsync(proposal.ResourceId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el apunte asociado a la propuesta.");

        if (!resource.IsNote || !resource.IsApproved)
        {
            throw new DomainException("El apunte asociado ya no está publicado.");
        }

        if (proposal.IsStale(resource.Version))
        {
            throw new ConflictException(
                "El apunte cambió desde que se creó esta propuesta. " +
                "Pedile al autor que la actualice sobre la versión vigente antes de aprobarla.");
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        resource.ApplyEdit(proposal.ProposedTitle, proposal.ProposedContent, proposal.AuthorId, now);
        proposal.Approve(reviewerId, now);

        var author = await _userRepository.GetByIdAsync(proposal.AuthorId, cancellationToken);
        author?.AddReputationPoints(ReputationPointsPerApprovedEdit);

        _resourceRepository.Update(resource);
        _proposalRepository.Update(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapProposalAsync(proposal, resource, cancellationToken);
    }

    public async Task<NoteEditProposalDto> RejectProposalAsync(
        Guid proposalId,
        Guid reviewerId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var proposal = await _proposalRepository.GetByIdAsync(proposalId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la propuesta con Id '{proposalId}'.");

        var resource = await _resourceRepository.GetByIdAsync(proposal.ResourceId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró el apunte asociado a la propuesta.");

        proposal.Reject(reviewerId, reason, _timeProvider.GetUtcNow().UtcDateTime);

        _proposalRepository.Update(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapProposalAsync(proposal, resource, cancellationToken);
    }

    private async Task EnsureDailyContributionLimitAsync(
        Guid authorId,
        CancellationToken cancellationToken)
    {
        await _contributionQuotaService.EnsureCanContributeAsync(authorId, cancellationToken);
    }

    private async Task<NoteEditProposalDto> MapProposalAsync(
        NoteEditProposal proposal,
        Resource resource,
        CancellationToken cancellationToken)
    {
        var unit = await _subjectRepository.GetUnitAsync(resource.UnitId, cancellationToken);
        var subject = unit is null
            ? null
            : await _subjectRepository.GetByIdAsync(unit.SubjectId, cancellationToken);
        var author = await _userRepository.GetByIdAsync(proposal.AuthorId, cancellationToken);

        return new NoteEditProposalDto(
            proposal.Id,
            proposal.ResourceId,
            resource.UnitId,
            subject?.Id ?? Guid.Empty,
            subject?.Name ?? "Materia",
            unit?.UnitNumber ?? 0,
            unit?.Title ?? "Unidad",
            resource.Title,
            resource.Content ?? string.Empty,
            resource.Version,
            proposal.ProposedTitle,
            proposal.ProposedContent,
            proposal.ChangeSummary,
            proposal.AuthorId,
            author?.FullName ?? "Usuario",
            proposal.CreatedAt,
            proposal.BaseVersion,
            // Solo una propuesta pendiente puede quedar desactualizada; una vez
            // revisada, la diferencia de versión es el resultado esperado.
            proposal.Status == NoteProposalStatus.Pending && proposal.IsStale(resource.Version),
            proposal.Status,
            proposal.ReviewedById,
            proposal.ReviewedAt,
            proposal.ReviewNote);
    }
}
