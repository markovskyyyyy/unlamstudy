using UnlamStudy.Application.Dtos.Discovery;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Application.Dtos.Subjects;

/// <summary>Referencia resumida a una materia vinculada como correlativa previa o posterior.</summary>
public record SubjectCorrelativeRefDto(
    Guid Id,
    string Code,
    string Name,
    int Year,
    bool IsApproved,
    bool IsInProgress);

/// <summary>Estado académico y relaciones de correlatividad de una materia del plan.</summary>
public record SubjectCorrelativeNodeDto(
    Guid Id,
    string Code,
    string Name,
    int Year,
    SubjectAcademicStatus Status,
    int? Grade,
    bool HasPrerequisites,
    IReadOnlyList<SubjectCorrelativeRefDto> Prerequisites,
    IReadOnlyList<SubjectCorrelativeRefDto> MissingPrerequisites,
    IReadOnlyList<SubjectCorrelativeRefDto> Unlocks,
    IReadOnlyList<ElectiveOptionDto> ElectiveOptions);

/// <summary>Totales de materias agrupadas por estado académico.</summary>
public record AcademicStatusSummaryDto(
    int TotalSubjects,
    int ApprovedCount,
    int InProgressCount,
    int AvailableCount,
    int BlockedCount);

/// <summary>Vista completa del árbol de correlatividades y estado académico del plan.</summary>
public record AcademicCorrelativesDto(
    AcademicStatusSummaryDto Summary,
    IReadOnlyList<SubjectCorrelativeNodeDto> Subjects);
