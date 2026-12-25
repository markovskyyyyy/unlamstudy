using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Discovery;
using UnlamStudy.Application.Dtos.Subjects;
using UnlamStudy.Application.Seed;
using UnlamStudy.Domain.Correlatives;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="ISubjectService" />
public class SubjectService : ISubjectService
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly ISubjectPrerequisiteRepository _prerequisiteRepository;
    private readonly IUserSubjectRepository _userSubjectRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SubjectService(
        ISubjectRepository subjectRepository,
        ISubjectPrerequisiteRepository prerequisiteRepository,
        IUserSubjectRepository userSubjectRepository,
        IUnitOfWork unitOfWork)
    {
        _subjectRepository = subjectRepository ?? throw new ArgumentNullException(nameof(subjectRepository));
        _prerequisiteRepository = prerequisiteRepository ?? throw new ArgumentNullException(nameof(prerequisiteRepository));
        _userSubjectRepository = userSubjectRepository ?? throw new ArgumentNullException(nameof(userSubjectRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task<IReadOnlyList<SubjectDto>> GetSubjectsByYearAsync(
        int year,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (year <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "El año debe ser mayor a cero.");
        }

        var subjects = await _subjectRepository.GetByYearAsync(year, cancellationToken);
        var userSubjects = await GetUserSubjectMapAsync(userId, cancellationToken);

        return subjects
            .Select(subject => MapToDto(subject, userSubjects.GetValueOrDefault(subject.Id)))
            .ToList();
    }

    public async Task<IReadOnlyList<SubjectDto>> GetAllSubjectsAsync(
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var userSubjects = await GetUserSubjectMapAsync(userId, cancellationToken);

        return subjects
            .Select(subject => MapToDto(subject, userSubjects.GetValueOrDefault(subject.Id)))
            .ToList();
    }

    public async Task<IReadOnlyList<UnitDto>> GetUnitsBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        return subject.Units
            .OrderBy(unit => unit.UnitNumber)
            .Select(unit => new UnitDto(unit.Id, unit.SubjectId, unit.UnitNumber, unit.Title))
            .ToList();
    }

    public async Task AddMySubjectAsync(Guid userId, Guid subjectId, CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        var existing = await _userSubjectRepository.GetAsync(userId, subjectId, cancellationToken);
        if (existing is not null)
        {
            if (existing.IsApproved)
            {
                throw new DomainException(
                    "La materia ya está marcada como aprobada. Quitá la aprobación si querés cursarla.");
            }

            return;
        }

        await _userSubjectRepository.AddAsync(
            new UserSubject(Guid.NewGuid(), userId, subject.Id),
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveMySubjectAsync(Guid userId, Guid subjectId, CancellationToken cancellationToken = default)
    {
        var existing = await _userSubjectRepository.GetAsync(userId, subjectId, cancellationToken);
        if (existing is null)
        {
            return;
        }

        if (existing.IsApproved)
        {
            throw new DomainException(
                "No podés quitar una materia aprobada. Quitá primero su aprobación.");
        }

        await _userSubjectRepository.RemoveAsync(existing, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkMySubjectApprovedAsync(
        Guid userId,
        Guid subjectId,
        int? grade,
        CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        var existing = await _userSubjectRepository.GetAsync(userId, subjectId, cancellationToken);
        if (existing is null)
        {
            existing = new UserSubject(Guid.NewGuid(), userId, subject.Id);
            existing.MarkApproved(grade);
            await _userSubjectRepository.AddAsync(existing, cancellationToken);
        }
        else if (existing.IsApproved)
        {
            existing.SetGrade(grade);
        }
        else
        {
            existing.MarkApproved(grade);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearMySubjectApprovalAsync(
        Guid userId,
        Guid subjectId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _userSubjectRepository.GetAsync(userId, subjectId, cancellationToken);
        if (existing is null || !existing.IsApproved)
        {
            return;
        }

        // Se elimina la fila para que la materia quede libre: no vuelve a "Mis materias".
        await _userSubjectRepository.RemoveAsync(existing, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SubjectDto>> SeedFirstYearSubjectsAsync(CancellationToken cancellationToken = default)
    {
        if (await _subjectRepository.AnyAsync(cancellationToken))
        {
            var existing = await _subjectRepository.GetAllAsync(cancellationToken);
            return existing.Select(subject => MapToDto(subject)).ToList();
        }

        var subjects = FirstYearSubjects.Create();

        await _subjectRepository.AddRangeAsync(subjects, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return subjects.Select(subject => MapToDto(subject)).ToList();
    }

    public async Task<IReadOnlyList<SubjectDto>> SeedAllSubjectsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _subjectRepository.GetAllAsync(cancellationToken);
        var existingCodes = existing
            .Select(subject => subject.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = new List<Subject>();

        foreach (var subject in CurriculumSubjects.Create())
        {
            if (existingCodes.Add(subject.Code))
            {
                missing.Add(subject);
            }
        }

        if (missing.Count == 0)
        {
            return existing.Select(subject => MapToDto(subject)).ToList();
        }

        await _subjectRepository.AddRangeAsync(missing, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return existing
            .Concat(missing)
            .OrderBy(subject => subject.Code, StringComparer.Ordinal)
            .Select(subject => MapToDto(subject))
            .ToList();
    }

    public async Task<int> SyncPrerequisitesAsync(CancellationToken cancellationToken = default)
    {
        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var subjectByCode = subjects.ToDictionary(subject => subject.Code, StringComparer.OrdinalIgnoreCase);
        var existingLinks = await _prerequisiteRepository.GetAllAsync(cancellationToken);

        var desiredPairs = new HashSet<(Guid SubjectId, Guid PrerequisiteSubjectId)>();

        foreach (var (subjectCode, prerequisiteCodes) in CurriculumPrerequisites.RequiredBySubjectCode)
        {
            if (!subjectByCode.TryGetValue(subjectCode, out var subject))
            {
                continue;
            }

            foreach (var prerequisiteCode in prerequisiteCodes)
            {
                if (!subjectByCode.TryGetValue(prerequisiteCode, out var prerequisite))
                {
                    continue;
                }

                if (subject.Id == prerequisite.Id)
                {
                    continue;
                }

                desiredPairs.Add((subject.Id, prerequisite.Id));
            }
        }

        var existingPairs = existingLinks
            .Select(link => (link.SubjectId, link.PrerequisiteSubjectId))
            .ToHashSet();

        var toAdd = desiredPairs
            .Where(pair => !existingPairs.Contains(pair))
            .Select(pair => new SubjectPrerequisite(Guid.NewGuid(), pair.SubjectId, pair.PrerequisiteSubjectId))
            .ToList();

        var toRemove = existingLinks
            .Where(link => !desiredPairs.Contains((link.SubjectId, link.PrerequisiteSubjectId)))
            .ToList();

        if (toAdd.Count > 0)
        {
            await _prerequisiteRepository.AddRangeAsync(toAdd, cancellationToken);
        }

        if (toRemove.Count > 0)
        {
            _prerequisiteRepository.RemoveRange(toRemove);
        }

        if (toAdd.Count > 0 || toRemove.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return desiredPairs.Count;
    }

    public async Task<AcademicCorrelativesDto> GetAcademicCorrelativesAsync(
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var subjects = await _subjectRepository.GetAllAsync(cancellationToken);
        var links = await _prerequisiteRepository.GetAllAsync(cancellationToken);
        var userSubjectBySubjectId = await GetUserSubjectMapAsync(userId, cancellationToken);

        var subjectById = subjects.ToDictionary(subject => subject.Id);
        var approvedIds = userSubjectBySubjectId.Values
            .Where(userSubject => userSubject.IsApproved)
            .Select(userSubject => userSubject.SubjectId)
            .ToHashSet();
        var inProgressIds = userSubjectBySubjectId.Values
            .Where(userSubject => !userSubject.IsApproved)
            .Select(userSubject => userSubject.SubjectId)
            .ToHashSet();

        var prereqIdsBySubjectId = links
            .GroupBy(link => link.SubjectId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Guid>)group.Select(link => link.PrerequisiteSubjectId).ToList());

        var unlockIdsBySubjectId = links
            .GroupBy(link => link.PrerequisiteSubjectId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Guid>)group.Select(link => link.SubjectId).ToList());

        var nodes = subjects
            .OrderBy(subject => subject.Year)
            .ThenBy(subject => subject.Code, StringComparer.Ordinal)
            .Select(subject => BuildCorrelativeNode(
                subject,
                prereqIdsBySubjectId.GetValueOrDefault(subject.Id) ?? Array.Empty<Guid>(),
                unlockIdsBySubjectId.GetValueOrDefault(subject.Id) ?? Array.Empty<Guid>(),
                subjectById,
                userSubjectBySubjectId,
                approvedIds,
                inProgressIds))
            .ToList();

        var summary = new AcademicStatusSummaryDto(
            TotalSubjects: nodes.Count,
            ApprovedCount: nodes.Count(node => node.Status == SubjectAcademicStatus.Approved),
            InProgressCount: nodes.Count(node => node.Status == SubjectAcademicStatus.InProgress),
            AvailableCount: nodes.Count(node => node.Status == SubjectAcademicStatus.Available),
            BlockedCount: nodes.Count(node => node.Status == SubjectAcademicStatus.Blocked));

        return new AcademicCorrelativesDto(summary, nodes);
    }

    public async Task<SubjectCorrelativeNodeDto> GetSubjectCorrelativesAsync(
        Guid subjectId,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var subject = await _subjectRepository.GetByIdAsync(subjectId, cancellationToken)
            ?? throw new KeyNotFoundException($"No se encontró la materia con Id '{subjectId}'.");

        var prerequisiteLinks = await _prerequisiteRepository.GetPrerequisitesForSubjectAsync(subjectId, cancellationToken);
        var unlockedLinks = await _prerequisiteRepository.GetUnlockedBySubjectAsync(subjectId, cancellationToken);
        var userSubjectBySubjectId = await GetUserSubjectMapAsync(userId, cancellationToken);

        var approvedIds = userSubjectBySubjectId.Values
            .Where(userSubject => userSubject.IsApproved)
            .Select(userSubject => userSubject.SubjectId)
            .ToHashSet();
        var inProgressIds = userSubjectBySubjectId.Values
            .Where(userSubject => !userSubject.IsApproved)
            .Select(userSubject => userSubject.SubjectId)
            .ToHashSet();

        Dictionary<Guid, Subject> subjectById;
        if (prerequisiteLinks.Count > 0 || unlockedLinks.Count > 0)
        {
            var allSubjects = await _subjectRepository.GetAllAsync(cancellationToken);
            subjectById = allSubjects.ToDictionary(item => item.Id);
            subjectById.TryAdd(subject.Id, subject);
        }
        else
        {
            subjectById = new Dictionary<Guid, Subject> { [subject.Id] = subject };
        }

        return BuildCorrelativeNode(
            subject,
            prerequisiteLinks.Select(link => link.PrerequisiteSubjectId),
            unlockedLinks.Select(link => link.SubjectId),
            subjectById,
            userSubjectBySubjectId,
            approvedIds,
            inProgressIds);
    }

    private static SubjectCorrelativeNodeDto BuildCorrelativeNode(
        Subject subject,
        IEnumerable<Guid> rawPrerequisiteIds,
        IEnumerable<Guid> rawUnlockIds,
        IReadOnlyDictionary<Guid, Subject> subjectById,
        IReadOnlyDictionary<Guid, UserSubject> userSubjectBySubjectId,
        IReadOnlySet<Guid> approvedIds,
        IReadOnlySet<Guid> inProgressIds)
    {
        var validPrerequisiteIds = rawPrerequisiteIds
            .Where(id => id != Guid.Empty && id != subject.Id && subjectById.ContainsKey(id))
            .Distinct()
            .ToList();

        var validUnlockIds = rawUnlockIds
            .Where(id => id != Guid.Empty && id != subject.Id && subjectById.ContainsKey(id))
            .Distinct()
            .ToList();

        var evaluation = SubjectCorrelativityEvaluator.Evaluate(
            subject.Id,
            validPrerequisiteIds,
            approvedIds,
            inProgressIds);

        var prerequisites = MapCorrelativeRefs(validPrerequisiteIds, subjectById, userSubjectBySubjectId);
        var missingPrerequisites = MapCorrelativeRefs(evaluation.MissingPrerequisiteIds, subjectById, userSubjectBySubjectId);
        var unlocks = MapCorrelativeRefs(validUnlockIds, subjectById, userSubjectBySubjectId);

        var electiveOptions = CurriculumPrerequisites
            .GetElectiveOptionsForSubject(subject.Code)
            .Select(option => new ElectiveOptionDto(option.Key, option.Code, option.Name, option.WeeklyHours))
            .ToList();

        var userSubject = userSubjectBySubjectId.GetValueOrDefault(subject.Id);
        var grade = userSubject?.IsApproved == true ? userSubject.Grade : null;

        return new SubjectCorrelativeNodeDto(
            subject.Id,
            subject.Code,
            subject.Name,
            subject.Year,
            evaluation.Status,
            grade,
            prerequisites.Count > 0,
            prerequisites,
            missingPrerequisites,
            unlocks,
            electiveOptions);
    }

    private static IReadOnlyList<SubjectCorrelativeRefDto> MapCorrelativeRefs(
        IEnumerable<Guid> subjectIds,
        IReadOnlyDictionary<Guid, Subject> subjectById,
        IReadOnlyDictionary<Guid, UserSubject> userSubjectBySubjectId) =>
        subjectIds
            .Where(id => subjectById.ContainsKey(id))
            .Select(id =>
            {
                var related = subjectById[id];
                var relatedUserSubject = userSubjectBySubjectId.GetValueOrDefault(id);

                return new SubjectCorrelativeRefDto(
                    related.Id,
                    related.Code,
                    related.Name,
                    related.Year,
                    relatedUserSubject?.IsApproved ?? false,
                    relatedUserSubject is not null && !relatedUserSubject.IsApproved);
            })
            .OrderBy(item => item.Year)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToList();

    private async Task<Dictionary<Guid, UserSubject>> GetUserSubjectMapAsync(
        Guid? userId,
        CancellationToken cancellationToken) =>
        userId is null
            ? new Dictionary<Guid, UserSubject>()
            : (await _userSubjectRepository.GetByUserAsync(userId.Value, cancellationToken))
                .ToDictionary(userSubject => userSubject.SubjectId);

    internal static SubjectDto MapToDto(Subject subject, UserSubject? userSubject = null) => new(
        subject.Id,
        subject.Name,
        subject.Code,
        subject.Year,
        subject.Units
            .OrderBy(u => u.UnitNumber)
            .Select(u => new UnitDto(u.Id, u.SubjectId, u.UnitNumber, u.Title))
            .ToList(),
        userSubject is not null && !userSubject.IsApproved,
        userSubject?.IsApproved ?? false,
        userSubject?.Grade);
}
