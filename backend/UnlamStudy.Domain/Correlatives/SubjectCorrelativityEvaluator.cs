using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Domain.Correlatives;

/// <summary>Resultado de evaluar el estado académico de una materia frente a sus correlativas.</summary>
public record SubjectCorrelativityEvaluation(
    SubjectAcademicStatus Status,
    IReadOnlyList<Guid> MissingPrerequisiteIds);

/// <summary>
/// Regla de dominio que determina el estado académico de una materia y sus
/// correlativas faltantes cruzando el plan con las materias aprobadas y en curso.
/// </summary>
public static class SubjectCorrelativityEvaluator
{
    public static SubjectCorrelativityEvaluation Evaluate(
        Guid subjectId,
        IEnumerable<Guid> prerequisiteIds,
        IReadOnlySet<Guid> approvedSubjectIds,
        IReadOnlySet<Guid> inProgressSubjectIds)
    {
        ArgumentNullException.ThrowIfNull(prerequisiteIds);
        ArgumentNullException.ThrowIfNull(approvedSubjectIds);
        ArgumentNullException.ThrowIfNull(inProgressSubjectIds);

        var distinctPrerequisiteIds = prerequisiteIds
            .Where(id => id != Guid.Empty && id != subjectId)
            .Distinct()
            .ToList();

        if (approvedSubjectIds.Contains(subjectId))
        {
            return new SubjectCorrelativityEvaluation(
                SubjectAcademicStatus.Approved,
                Array.Empty<Guid>());
        }

        // Solo las materias aprobadas cumplen correlatividad; una materia en curso sigue faltando.
        var missingPrerequisiteIds = distinctPrerequisiteIds
            .Where(id => !approvedSubjectIds.Contains(id))
            .ToList();

        if (inProgressSubjectIds.Contains(subjectId))
        {
            return new SubjectCorrelativityEvaluation(
                SubjectAcademicStatus.InProgress,
                missingPrerequisiteIds);
        }

        if (distinctPrerequisiteIds.Count == 0 || missingPrerequisiteIds.Count == 0)
        {
            return new SubjectCorrelativityEvaluation(
                SubjectAcademicStatus.Available,
                Array.Empty<Guid>());
        }

        return new SubjectCorrelativityEvaluation(
            SubjectAcademicStatus.Blocked,
            missingPrerequisiteIds);
    }
}
