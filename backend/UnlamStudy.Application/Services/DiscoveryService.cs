using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Discovery;
using UnlamStudy.Application.Seed;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exams;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IDiscoveryService" />
public class DiscoveryService : IDiscoveryService
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly ISubjectPrerequisiteRepository _prerequisiteRepository;
    private readonly IUserRepository _userRepository;
    private readonly IResourceRepository _resourceRepository;
    private readonly IExamRepository _examRepository;
    private readonly IStudyGuideRepository _guideRepository;
    private readonly IUserSubjectRepository _userSubjectRepository;
    private readonly IExamAttemptRepository _attemptRepository;
    private readonly IGuideCompletionRepository _completionRepository;

    public DiscoveryService(
        ISubjectRepository subjectRepository,
        ISubjectPrerequisiteRepository prerequisiteRepository,
        IUserRepository userRepository,
        IResourceRepository resourceRepository,
        IExamRepository examRepository,
        IStudyGuideRepository guideRepository,
        IUserSubjectRepository userSubjectRepository,
        IExamAttemptRepository attemptRepository,
        IGuideCompletionRepository completionRepository)
    {
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _prerequisiteRepository = prerequisiteRepository ?? throw new ArgumentNullException(nameof(prerequisiteRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _resourceRepository = resourceRepository ?? throw new ArgumentNullException(nameof(resourceRepository));
        _examRepository = examRepository ?? throw new ArgumentNullException(nameof(examRepository));
        _guideRepository = guideRepository ?? throw new ArgumentNullException(nameof(guideRepository));
        _userSubjectRepository = userSubjectRepository ?? throw new ArgumentNullException(nameof(userSubjectRepository));
        _attemptRepository = attemptRepository ?? throw new ArgumentNullException(nameof(attemptRepository));
        _completionRepository = completionRepository ?? throw new ArgumentNullException(nameof(completionRepository));
    }

    public async Task<PlatformStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var subjects = await _subjectRepository.CountAsync(cancellationToken);
        var units = await _subjectRepository.CountUnitsAsync(cancellationToken);
        var resources = await _resourceRepository.CountByStatusAsync(ResourceStatus.Approved, cancellationToken);
        var exams = await _examRepository.CountByStatusAsync(ExamStatus.Approved, cancellationToken);
        var guides = await _guideRepository.CountByStatusAsync(GuideStatus.Approved, cancellationToken);
        var students = await _userRepository.CountAsync(cancellationToken);
        var attempts = await _attemptRepository.CountAsync(cancellationToken);
        var completions = await _completionRepository.CountAsync(cancellationToken);

        return new PlatformStatsDto(subjects, units, resources, exams, guides, students, attempts, completions);
    }

    public async Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboardAsync(
        int take = 10,
        CancellationToken cancellationToken = default)
    {
        var users = await _userRepository.GetTopByReputationAsync(Math.Clamp(take, 1, 100), cancellationToken);

        var approvedResources = await _resourceRepository.GetByStatusAsync(ResourceStatus.Approved, cancellationToken);
        var approvedExams = await _examRepository.GetByStatusAsync(ExamStatus.Approved, cancellationToken);
        var approvedGuides = await _guideRepository.GetByStatusAsync(GuideStatus.Approved, cancellationToken);

        var contributions = approvedResources
            .Select(resource => resource.UploadedById)
            .Concat(approvedExams.Select(exam => exam.UploadedById))
            .Concat(approvedGuides.Select(guide => guide.UploadedById))
            .GroupBy(userId => userId)
            .ToDictionary(group => group.Key, group => group.Count());

        return users
            .Select((user, index) => new LeaderboardEntryDto(
                index + 1,
                user.Id,
                user.FullName,
                user.Role.ToString(),
                user.ReputationPoints,
                contributions.GetValueOrDefault(user.Id)))
            .ToList();
    }

    public async Task<SearchResultsDto> SearchAsync(
        string query,
        int limitPerKind = 6,
        CancellationToken cancellationToken = default)
    {
        var term = (query ?? string.Empty).Trim();

        if (term.Length < 2)
        {
            return new SearchResultsDto(term, 0, Array.Empty<SearchResultDto>());
        }

        var limit = Math.Clamp(limitPerKind, 1, 20);
        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var subjectById = subjects.ToDictionary(subject => subject.Id);
        var subjectByUnitId = subjects
            .SelectMany(subject => subject.Units.Select(unit => new { unit.Id, Subject = subject }))
            .ToDictionary(item => item.Id, item => item.Subject);

        var results = new List<(int Order, SearchResultDto Result)>();

        foreach (var subject in subjects.Where(subject => Matches(subject.Name, term) || Matches(subject.Code, term)))
        {
            results.Add((0, new SearchResultDto(
                "Subject",
                subject.Id,
                subject.Id,
                subject.Name,
                subject.Name,
                $"Código {subject.Code} · {subject.Units.Count} unidades",
                null,
                DateTime.UtcNow)));
        }

        var guides = await _guideRepository.GetByStatusAsync(GuideStatus.Approved, cancellationToken);
        foreach (var guide in guides
                     .Where(guide => Matches(guide.Title, term) || Matches(guide.Description, term))
                     .OrderByDescending(guide => guide.UpdatedAt ?? guide.CreatedAt)
                     .Take(limit))
        {
            var subject = subjectById.GetValueOrDefault(guide.SubjectId);
            results.Add((1, new SearchResultDto(
                "Guide",
                guide.Id,
                guide.SubjectId,
                subject?.Name ?? "Sin materia",
                guide.Title,
                $"{guide.TopicCount} temas · {guide.QuestionCount} preguntas · {subject?.Name}",
                null,
                guide.UpdatedAt ?? guide.CreatedAt)));
        }

        var exams = await _examRepository.GetByStatusAsync(ExamStatus.Approved, cancellationToken);
        foreach (var exam in exams
                     .Where(exam => Matches(exam.Title, term) || Matches(exam.Description, term))
                     .OrderByDescending(exam => exam.CreatedAt)
                     .Take(limit))
        {
            var subject = subjectById.GetValueOrDefault(exam.SubjectId);
            results.Add((2, new SearchResultDto(
                "Exam",
                exam.Id,
                exam.SubjectId,
                subject?.Name ?? "Sin materia",
                exam.Title,
                $"{ExamTypeLabel(exam.ExamType)} · {exam.ItemCount} ítems · {subject?.Name}",
                null,
                exam.CreatedAt)));
        }

        var resources = await _resourceRepository.GetByStatusAsync(ResourceStatus.Approved, cancellationToken);
        foreach (var resource in resources
                     .Where(resource => Matches(resource.Title, term) || Matches(resource.Url, term))
                     .OrderByDescending(resource => resource.CreatedAt)
                     .Take(limit))
        {
            var subject = subjectByUnitId.GetValueOrDefault(resource.UnitId);
            results.Add((3, new SearchResultDto(
                "Resource",
                resource.Id,
                subject?.Id ?? Guid.Empty,
                subject?.Name ?? "Sin materia",
                resource.Title,
                $"{ResourceTypeLabel(resource.ResourceType)} · {subject?.Name}",
                resource.Url,
                resource.CreatedAt)));
        }

        var ordered = results
            .OrderBy(item => item.Order)
            .ThenByDescending(item => item.Result.CreatedAt)
            .Select(item => item.Result)
            .ToList();

        return new SearchResultsDto(term, ordered.Count, ordered);
    }

    public async Task<SubjectOverviewDto> GetSubjectOverviewAsync(
        Guid subjectId,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        var resources = await _resourceRepository.GetApprovedBySubjectAsync(subjectId, cancellationToken);
        var exams = (await _examRepository.GetBySubjectAsync(subjectId, cancellationToken))
            .Where(exam => exam.IsApproved)
            .ToList();
        var guides = (await _guideRepository.GetBySubjectAsync(subjectId, cancellationToken))
            .Where(guide => guide.IsApproved)
            .ToList();

        var isMine = false;
        UserSubject? userSubject = null;
        var userSubjectBySubjectId = new Dictionary<Guid, UserSubject>();
        var myCompletedGuides = 0;
        var myExamAttempts = 0;

        if (userId is not null)
        {
            var userSubjects = await _userSubjectRepository.GetByUserAsync(userId.Value, cancellationToken);
            userSubjectBySubjectId = userSubjects.ToDictionary(item => item.SubjectId);
            userSubject = userSubjectBySubjectId.GetValueOrDefault(subjectId);
            isMine = userSubject is not null && !userSubject.IsApproved;

            var guideIds = guides.Select(guide => guide.Id).ToHashSet();
            var examIds = exams.Select(exam => exam.Id).ToHashSet();

            var completions = await _completionRepository.GetByUserAsync(userId.Value, cancellationToken);
            var attempts = await _attemptRepository.GetByUserAsync(userId.Value, cancellationToken);

            myCompletedGuides = completions.Count(completion => guideIds.Contains(completion.StudyGuideId));
            myExamAttempts = attempts.Count(attempt => examIds.Contains(attempt.ExamId));
        }

        var prerequisiteLinks = await _prerequisiteRepository.GetPrerequisitesForSubjectAsync(subjectId, cancellationToken);
        var unlockedLinks = await _prerequisiteRepository.GetUnlockedBySubjectAsync(subjectId, cancellationToken);

        IReadOnlyList<RelatedSubjectDto> prerequisites = Array.Empty<RelatedSubjectDto>();
        IReadOnlyList<RelatedSubjectDto> unlocks = Array.Empty<RelatedSubjectDto>();

        if (prerequisiteLinks.Count > 0 || unlockedLinks.Count > 0)
        {
            var allSubjects = await _subjectRepository.GetAllAsync(cancellationToken);
            var subjectById = allSubjects.ToDictionary(item => item.Id);

            prerequisites = MapRelatedSubjects(
                prerequisiteLinks.Select(link => link.PrerequisiteSubjectId),
                subjectById,
                userSubjectBySubjectId);

            unlocks = MapRelatedSubjects(
                unlockedLinks.Select(link => link.SubjectId),
                subjectById,
                userSubjectBySubjectId);
        }

        var electiveOptions = CurriculumPrerequisites
            .GetElectiveOptionsForSubject(subject.Code)
            .Select(option => new ElectiveOptionDto(option.Key, option.Code, option.Name, option.WeeklyHours))
            .ToList();

        var resourcesByUnit = resources
            .GroupBy(resource => resource.UnitId)
            .ToDictionary(group => group.Key, group => group.Count());

        var units = subject.Units
            .OrderBy(unit => unit.UnitNumber)
            .Select(unit => new SubjectUnitDto(
                unit.Id,
                unit.UnitNumber,
                unit.Title,
                resourcesByUnit.GetValueOrDefault(unit.Id)))
            .ToList();

        return new SubjectOverviewDto(
            subject.Id,
            subject.Name,
            subject.Code,
            subject.Year,
            isMine,
            userSubject?.IsApproved ?? false,
            userSubject?.Grade,
            resources.Count,
            exams.Count,
            guides.Count,
            myCompletedGuides,
            myExamAttempts,
            units,
            prerequisites,
            unlocks,
            electiveOptions);
    }

    private static IReadOnlyList<RelatedSubjectDto> MapRelatedSubjects(
        IEnumerable<Guid> subjectIds,
        IReadOnlyDictionary<Guid, Subject> subjectById,
        IReadOnlyDictionary<Guid, UserSubject> userSubjectBySubjectId) =>
        subjectIds
            .Distinct()
            .Where(id => subjectById.ContainsKey(id))
            .Select(id =>
            {
                var related = subjectById[id];
                var relatedUserSubject = userSubjectBySubjectId.GetValueOrDefault(id);

                return new RelatedSubjectDto(
                    related.Id,
                    related.Name,
                    related.Code,
                    related.Year,
                    relatedUserSubject?.IsApproved ?? false,
                    relatedUserSubject is not null && !relatedUserSubject.IsApproved);
            })
            .OrderBy(item => item.Year)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToList();

    private static bool Matches(string? text, string term) =>
        !string.IsNullOrWhiteSpace(text) &&
        AnswerNormalizer.Normalize(text).Contains(AnswerNormalizer.Normalize(term), StringComparison.Ordinal);

    private static string ExamTypeLabel(ExamType type) => type switch
    {
        ExamType.Parcial1 => "1° Parcial",
        ExamType.Parcial2 => "2° Parcial",
        ExamType.Recuperatorio => "Recuperatorio",
        ExamType.Final => "Final",
        _ => "Práctica"
    };

    private static string ResourceTypeLabel(ResourceType type) => type switch
    {
        ResourceType.Drive => "Google Drive",
        ResourceType.PdfLink => "PDF",
        ResourceType.Video => "Video",
        _ => "Resumen"
    };
}
