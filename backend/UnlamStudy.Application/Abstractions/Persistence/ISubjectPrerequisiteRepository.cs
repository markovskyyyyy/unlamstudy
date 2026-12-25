using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Acceso a la persistencia de las correlatividades entre materias.</summary>
public interface ISubjectPrerequisiteRepository
{
    Task<IReadOnlyList<SubjectPrerequisite>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Devuelve las correlativas previas requeridas por la materia indicada.</summary>
    Task<IReadOnlyList<SubjectPrerequisite>> GetPrerequisitesForSubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default);

    /// <summary>Devuelve las materias posteriores que requieren la materia indicada.</summary>
    Task<IReadOnlyList<SubjectPrerequisite>> GetUnlockedBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IEnumerable<SubjectPrerequisite> prerequisites,
        CancellationToken cancellationToken = default);

    void RemoveRange(IEnumerable<SubjectPrerequisite> prerequisites);
}
