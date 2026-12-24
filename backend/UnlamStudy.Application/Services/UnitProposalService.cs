using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IUnitProposalService" />
public class UnitProposalService : IUnitProposalService
{
    /// <summary>Puntos de reputación por una propuesta de unidades aprobada.</summary>
    public const int ReputationPointsPerApprovedUnitProposal = 10;

    private readonly IUnitProposalRepository _proposalRepository;
    private readonly ISubjectRepository _subjectRepository;
    private readonly IResourceRepository _resourceRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IContributionQuotaService _contributionQuotaService;

    public UnitProposalService(
        IUnitProposalRepository proposalRepository,
        ISubjectRepository subjectRepository,
        IResourceRepository resourceRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IContributionQuotaService contributionQuotaService)
    {
        _proposalRepository = proposalRepository ?? throw new ArgumentNullException(nameof(proposalRepository));
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _resourceRepository = resourceRepository ?? throw new ArgumentNullException(nameof(resourceRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _contributionQuotaService = contributionQuotaService
            ?? throw new ArgumentNullException(nameof(contributionQuotaService));
    }

    public async Task<UnitProposalDto> CreateAsync(
        Guid subjectId,
        SaveUnitProposalDto request,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        var existing = await _proposalRepository.GetPendingByAuthorAndSubjectAsync(
            authorId,
            subjectId,
            cancellationToken);

        if (existing is not null)
        {
            throw new DomainException(
                "Ya tenés una propuesta pendiente para esta materia. Editala o cancelala antes de crear otra.");
        }

        var proposal = new UnitProposal(
            Guid.NewGuid(),
            subject.Id,
            authorId,
            BuildItems(request, subject),
            request.ChangeSummary,
            _timeProvider.GetUtcNow().UtcDateTime);

        await _contributionQuotaService.EnsureCanContributeAsync(authorId, cancellationToken);

        await _proposalRepository.AddAsync(proposal, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapAsync(proposal, cancellationToken);
    }

    public async Task<IReadOnlyList<UnitProposalDto>> GetMineAsync(
        Guid subjectId,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        var proposals = await _proposalRepository.GetByAuthorAndSubjectAsync(
            authorId,
            subjectId,
            cancellationToken);

        var result = new List<UnitProposalDto>(proposals.Count);

        foreach (var proposal in proposals)
        {
            result.Add(await MapAsync(proposal, cancellationToken));
        }

        return result;
    }

    public async Task<UnitProposalDto> UpdateAsync(
        Guid subjectId,
        Guid proposalId,
        SaveUnitProposalDto request,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var proposal = await GetOwnedPendingAsync(
            subjectId,
            proposalId,
            authorId,
            cancellationToken);

        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        proposal.Update(
            BuildItems(request, subject),
            request.ChangeSummary,
            _timeProvider.GetUtcNow().UtcDateTime);

        _proposalRepository.Update(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapAsync(proposal, cancellationToken);
    }

    public async Task CancelAsync(
        Guid subjectId,
        Guid proposalId,
        Guid authorId,
        CancellationToken cancellationToken = default)
    {
        var proposal = await GetOwnedPendingAsync(
            subjectId,
            proposalId,
            authorId,
            cancellationToken);

        _proposalRepository.Remove(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UnitProposalDto>> GetPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var proposals = await _proposalRepository.GetPendingAsync(cancellationToken);
        var result = new List<UnitProposalDto>(proposals.Count);

        foreach (var proposal in proposals)
        {
            result.Add(await MapAsync(proposal, cancellationToken));
        }

        return result;
    }

    public async Task<UnitProposalDto> ApproveAsync(
        Guid proposalId,
        Guid reviewerId,
        CancellationToken cancellationToken = default)
    {
        var proposal = await _proposalRepository.GetByIdAsync(proposalId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la propuesta con Id '{proposalId}'.");

        if (proposal.Status != UnitProposalStatus.Pending)
        {
            throw new DomainException("La propuesta ya fue revisada.");
        }

        if (proposal.AuthorId == reviewerId)
        {
            throw new DomainException("No podés aprobar tu propia propuesta de unidades.");
        }

        var subject = await _subjectRepository.GetByIdAsync(proposal.SubjectId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró la materia asociada a la propuesta.");

        await ApplyStructureAsync(proposal, subject, reviewerId, cancellationToken);

        return await MapAsync(proposal, subject, cancellationToken);
    }

    public async Task<UnitProposalDto> RejectAsync(
        Guid proposalId,
        Guid reviewerId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var proposal = await _proposalRepository.GetByIdAsync(proposalId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la propuesta con Id '{proposalId}'.");

        proposal.Reject(reviewerId, reason, _timeProvider.GetUtcNow().UtcDateTime);

        _proposalRepository.Update(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await MapAsync(proposal, cancellationToken);
    }

    /// <summary>
    /// Aplica la estructura aprobada. Las unidades existentes referenciadas conservan su
    /// Id y se renombran/reordenan; las nuevas se agregan. Las unidades omitidas solo se
    /// eliminan si no tienen recursos asociados. El reordenamiento usa números temporales
    /// para no chocar con el índice único (SubjectId, UnitNumber).
    /// </summary>
    private async Task ApplyStructureAsync(
        UnitProposal proposal,
        Subject subject,
        Guid reviewerId,
        CancellationToken cancellationToken)
    {
        var items = proposal.Items.OrderBy(item => item.UnitNumber).ToList();
        var unitsById = subject.Units.ToDictionary(unit => unit.Id);
        var referencedIds = new HashSet<Guid>();

        foreach (var item in items.Where(item => item.ExistingUnitId is not null))
        {
            var existingId = item.ExistingUnitId!.Value;

            if (!unitsById.TryGetValue(existingId, out var existingUnit))
            {
                throw new ConflictException(
                    "La estructura de la materia cambió desde que se creó la propuesta. " +
                    "Pedile al autor que la actualice antes de aprobarla.");
            }

            referencedIds.Add(existingUnit.Id);
        }

        var preservedUnits = new List<Unit>();
        var removableUnits = new List<Unit>();

        foreach (var unit in subject.Units.Where(unit => !referencedIds.Contains(unit.Id)))
        {
            var resources = await _resourceRepository.GetByUnitAsync(unit.Id, cancellationToken);

            if (resources.Count > 0)
            {
                preservedUnits.Add(unit);
            }
            else
            {
                removableUnits.Add(unit);
            }
        }

        // Una unidad con contenido no puede desaparecer ni ceder su número a otra unidad.
        var preservedNumbers = preservedUnits.Select(unit => unit.UnitNumber).ToHashSet();
        var conflictingItem = items.FirstOrDefault(item => preservedNumbers.Contains(item.UnitNumber));

        if (conflictingItem is not null)
        {
            throw new ConflictException(
                $"La unidad {conflictingItem.UnitNumber} ya existe y tiene contenido asociado. " +
                "La propuesta no puede reutilizar ese número mientras esa unidad se conserve.");
        }

        foreach (var unit in removableUnits)
        {
            subject.RemoveUnit(unit);
            await _subjectRepository.RemoveUnitAsync(unit, cancellationToken);
        }

        var highestNumber = subject.Units
            .Select(unit => unit.UnitNumber)
            .Concat(items.Select(item => item.UnitNumber))
            .DefaultIfEmpty(0)
            .Max();
        var temporaryNumber = highestNumber + 1;

        var existingTargets = new List<(Unit Unit, UnitProposalItem Item)>();

        foreach (var item in items.Where(item => item.ExistingUnitId is not null))
        {
            var unit = unitsById[item.ExistingUnitId!.Value];
            unit.MoveTo(temporaryNumber++);
            existingTargets.Add((unit, item));
        }

        var newTargets = new List<(Unit Unit, UnitProposalItem Item)>();

        foreach (var item in items.Where(item => item.ExistingUnitId is null))
        {
            var unit = subject.AddUnit(temporaryNumber++, item.Title);
            await _subjectRepository.AddUnitAsync(unit, cancellationToken);
            newTargets.Add((unit, item));
        }

        // Primera fase: liberar los números actuales y persistir las unidades nuevas.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Segunda fase: asignar los números definitivos y aprobar la propuesta.
        foreach (var (unit, item) in existingTargets)
        {
            unit.Rename(item.Title);
            unit.MoveTo(item.UnitNumber);
        }

        foreach (var (unit, item) in newTargets)
        {
            unit.MoveTo(item.UnitNumber);
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        proposal.Approve(reviewerId, now);

        var author = await _userRepository.GetByIdAsync(proposal.AuthorId, cancellationToken);
        author?.AddReputationPoints(ReputationPointsPerApprovedUnitProposal);

        _proposalRepository.Update(proposal);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<UnitProposal> GetOwnedPendingAsync(
        Guid subjectId,
        Guid proposalId,
        Guid authorId,
        CancellationToken cancellationToken)
    {
        var proposal = await _proposalRepository.GetByIdAsync(proposalId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la propuesta con Id '{proposalId}'.");

        if (proposal.SubjectId != subjectId)
        {
            throw new KeyNotFoundException(
                $"No se encontró la propuesta con Id '{proposalId}' para la materia indicada.");
        }

        if (proposal.AuthorId != authorId)
        {
            throw new DomainException("No podés modificar una propuesta de otro usuario.");
        }

        if (proposal.Status != UnitProposalStatus.Pending)
        {
            throw new DomainException("La propuesta ya fue revisada.");
        }

        return proposal;
    }

    private static List<UnitProposalItem> BuildItems(SaveUnitProposalDto request, Subject subject)
    {
        if (request.Units is null || request.Units.Count == 0)
        {
            throw new DomainException("La propuesta debe incluir al menos una unidad.");
        }

        var subjectUnitIds = subject.Units.Select(unit => unit.Id).ToHashSet();
        var items = new List<UnitProposalItem>(request.Units.Count);

        foreach (var item in request.Units)
        {
            if (item is null)
            {
                throw new DomainException("La propuesta contiene una unidad vacía.");
            }

            if (item.ExistingUnitId is Guid existingUnitId &&
                existingUnitId != Guid.Empty &&
                !subjectUnitIds.Contains(existingUnitId))
            {
                throw new DomainException(
                    "Una de las unidades que intentás modificar ya no pertenece a esta materia.");
            }

            items.Add(new UnitProposalItem(
                Guid.NewGuid(),
                item.ExistingUnitId,
                item.UnitNumber,
                item.Title));
        }

        return items;
    }

    private async Task<UnitProposalDto> MapAsync(
        UnitProposal proposal,
        CancellationToken cancellationToken)
    {
        var subject = await _subjectRepository.GetByIdAsync(proposal.SubjectId, cancellationToken);
        return await MapAsync(proposal, subject, cancellationToken);
    }

    private async Task<UnitProposalDto> MapAsync(
        UnitProposal proposal,
        Subject? subject,
        CancellationToken cancellationToken)
    {
        var author = await _userRepository.GetByIdAsync(proposal.AuthorId, cancellationToken);

        return new UnitProposalDto(
            proposal.Id,
            proposal.SubjectId,
            subject?.Name ?? "Materia",
            proposal.AuthorId,
            author?.FullName ?? "Usuario",
            proposal.ChangeSummary,
            proposal.Status,
            proposal.CreatedAt,
            proposal.UpdatedAt,
            proposal.ReviewedById,
            proposal.ReviewedAt,
            proposal.ReviewNote,
            proposal.Items
                .OrderBy(item => item.UnitNumber)
                .Select(item => new UnitProposalItemDto(
                    item.ExistingUnitId,
                    item.UnitNumber,
                    item.Title))
                .ToList());
    }
}
