using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Application.Seed;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="ISubjectVoteService" />
public class SubjectVoteService : ISubjectVoteService
{
    private static readonly RecommendedModality[] ModalityOrder =
    [
        RecommendedModality.Cuatrimestre,
        RecommendedModality.Verano,
        RecommendedModality.Libre
    ];

    private readonly ISubjectRepository _subjectRepository;
    private readonly ISubjectVoteRepository _voteRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public SubjectVoteService(
        ISubjectRepository subjectRepository,
        ISubjectVoteRepository voteRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _voteRepository = voteRepository ?? throw new ArgumentNullException(nameof(voteRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<SubjectVotesDto> GetBySubjectAsync(
        Guid subjectId,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default)
    {
        var subject = await GetSubjectOrThrowAsync(subjectId, cancellationToken);
        return await BuildSubjectVotesDtoAsync(subject, currentUserId, cancellationToken);
    }

    public async Task<SubjectVotesDto> UpsertVoteAsync(
        Guid userId,
        Guid subjectId,
        UpsertSubjectVoteRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await EnsureInstitutionalUserAsync(userId, cancellationToken);
        var subject = await GetSubjectOrThrowAsync(subjectId, cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (CurriculumPrerequisites.IsElectiveSlot(subject.Code))
        {
            var elective = ResolveRequiredElective(request.ElectiveKey);
            var existing = await _voteRepository.GetByUserAndElectiveAsync(userId, elective.Key, cancellationToken);

            if (existing is null)
            {
                var vote = SubjectVote.ForElective(
                    Guid.NewGuid(),
                    userId,
                    elective.Key,
                    request.Difficulty,
                    request.RecommendedModality,
                    now);
                await _voteRepository.AddAsync(vote, cancellationToken);
            }
            else
            {
                existing.Update(request.Difficulty, request.RecommendedModality, now);
                _voteRepository.Update(existing);
            }
        }
        else
        {
            EnsureNoElectiveKeyForRegularSubject(request.ElectiveKey);
            var existing = await _voteRepository.GetByUserAndSubjectAsync(userId, subject.Id, cancellationToken);

            if (existing is null)
            {
                var vote = SubjectVote.ForSubject(
                    Guid.NewGuid(),
                    userId,
                    subject.Id,
                    request.Difficulty,
                    request.RecommendedModality,
                    now);
                await _voteRepository.AddAsync(vote, cancellationToken);
            }
            else
            {
                existing.Update(request.Difficulty, request.RecommendedModality, now);
                _voteRepository.Update(existing);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await BuildSubjectVotesDtoAsync(subject, userId, cancellationToken);
    }

    public async Task<SubjectVotesDto> DeleteVoteAsync(
        Guid userId,
        Guid subjectId,
        string? electiveKey = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureInstitutionalUserAsync(userId, cancellationToken);
        var subject = await GetSubjectOrThrowAsync(subjectId, cancellationToken);

        SubjectVote? existing;

        if (CurriculumPrerequisites.IsElectiveSlot(subject.Code))
        {
            var elective = ResolveRequiredElective(electiveKey);
            existing = await _voteRepository.GetByUserAndElectiveAsync(userId, elective.Key, cancellationToken);
        }
        else
        {
            EnsureNoElectiveKeyForRegularSubject(electiveKey);
            existing = await _voteRepository.GetByUserAndSubjectAsync(userId, subject.Id, cancellationToken);
        }

        if (existing is not null)
        {
            _voteRepository.Remove(existing);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await BuildSubjectVotesDtoAsync(subject, userId, cancellationToken);
    }

    private async Task<SubjectVotesDto> BuildSubjectVotesDtoAsync(
        Subject subject,
        Guid? currentUserId,
        CancellationToken cancellationToken)
    {
        if (CurriculumPrerequisites.IsElectiveSlot(subject.Code))
        {
            var options = CurriculumPrerequisites.ElectiveOptions;
            var keys = options.Select(option => option.Key).ToList();
            var allElectiveVotes = await _voteRepository.GetByElectiveKeysAsync(keys, cancellationToken);

            var votesByKey = allElectiveVotes
                .Where(vote => !string.IsNullOrWhiteSpace(vote.ElectiveKey))
                .GroupBy(vote => vote.ElectiveKey!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<SubjectVote>)group.ToList(), StringComparer.OrdinalIgnoreCase);

            var electives = options
                .Select(option => new ElectiveVoteSummaryDto(
                    option.Key,
                    option.Code,
                    option.Name,
                    option.WeeklyHours,
                    BuildSummary(votesByKey.GetValueOrDefault(option.Key, Array.Empty<SubjectVote>()), currentUserId)))
                .ToList();

            return new SubjectVotesDto(
                subject.Id,
                subject.Code,
                IsElectiveSlot: true,
                Summary: null,
                Electives: electives);
        }

        var votes = await _voteRepository.GetBySubjectAsync(subject.Id, cancellationToken);

        return new SubjectVotesDto(
            subject.Id,
            subject.Code,
            IsElectiveSlot: false,
            Summary: BuildSummary(votes, currentUserId),
            Electives: Array.Empty<ElectiveVoteSummaryDto>());
    }

    private static VoteSummaryDto BuildSummary(IReadOnlyList<SubjectVote> votes, Guid? currentUserId)
    {
        var difficultyCounts = new Dictionary<int, int>();
        var modalityCounts = new Dictionary<RecommendedModality, int>();
        SubjectVote? myVote = null;

        foreach (var vote in votes)
        {
            difficultyCounts[vote.Difficulty] = difficultyCounts.GetValueOrDefault(vote.Difficulty) + 1;
            modalityCounts[vote.RecommendedModality] = modalityCounts.GetValueOrDefault(vote.RecommendedModality) + 1;

            if (currentUserId.HasValue && vote.UserId == currentUserId.Value)
            {
                myVote = vote;
            }
        }

        var difficultyDistribution = Enumerable
            .Range(SubjectVote.MinimumDifficulty, SubjectVote.MaximumDifficulty - SubjectVote.MinimumDifficulty + 1)
            .Select(level => new DifficultyCountDto(level, difficultyCounts.GetValueOrDefault(level)))
            .ToList();

        var modalityDistribution = ModalityOrder
            .Select(modality => new ModalityCountDto(modality, modalityCounts.GetValueOrDefault(modality)))
            .ToList();

        RecommendedModality? recommendedModality = null;
        if (votes.Count > 0)
        {
            recommendedModality = modalityDistribution
                .OrderByDescending(item => item.Count)
                .ThenBy(item => Array.IndexOf(ModalityOrder, item.Modality))
                .First()
                .Modality;
        }

        var averageDifficulty = votes.Count == 0
            ? (double?)null
            : Math.Round(votes.Average(vote => vote.Difficulty), 2);

        var myVoteDto = myVote is null
            ? null
            : new MySubjectVoteDto(myVote.Difficulty, myVote.RecommendedModality, myVote.UpdatedAt);

        return new VoteSummaryDto(
            votes.Count,
            averageDifficulty,
            recommendedModality,
            difficultyDistribution,
            modalityDistribution,
            myVoteDto);
    }

    private async Task<Subject> GetSubjectOrThrowAsync(Guid subjectId, CancellationToken cancellationToken) =>
        await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
        ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

    private async Task EnsureInstitutionalUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("No se encontró el usuario autenticado.");

        if (!user.Email.EndsWith(User.RequiredEmailDomain, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException(
                $"Solo los estudiantes con correo institucional {User.RequiredEmailDomain} pueden votar.");
        }
    }

    private static ElectiveOptionDefinition ResolveRequiredElective(string? electiveKey)
    {
        if (string.IsNullOrWhiteSpace(electiveKey))
        {
            throw new DomainException("Elegí la materia electiva específica antes de registrar tu voto.");
        }

        return CurriculumPrerequisites.FindElectiveOption(electiveKey)
            ?? throw new DomainException("La materia electiva seleccionada no es válida.");
    }

    private static void EnsureNoElectiveKeyForRegularSubject(string? electiveKey)
    {
        if (!string.IsNullOrWhiteSpace(electiveKey))
        {
            throw new DomainException("Esta materia no corresponde a un espacio de electivas.");
        }
    }
}
