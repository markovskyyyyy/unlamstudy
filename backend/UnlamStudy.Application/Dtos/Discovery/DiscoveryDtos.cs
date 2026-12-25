namespace UnlamStudy.Application.Dtos.Discovery;

/// <summary>Métricas públicas de la plataforma para la portada y el panel.</summary>
public record PlatformStatsDto(
    int Subjects,
    int Units,
    int ApprovedResources,
    int ApprovedExams,
    int ApprovedGuides,
    int Students,
    int ExamAttempts,
    int GuideCompletions);

/// <summary>Entrada del ranking de estudiantes por reputación.</summary>
public record LeaderboardEntryDto(
    int Position,
    Guid UserId,
    string FullName,
    string Role,
    int ReputationPoints,
    int ApprovedContributions);

/// <summary>Resultado unificado de la búsqueda global.</summary>
public record SearchResultDto(
    string Kind,
    Guid Id,
    Guid SubjectId,
    string SubjectName,
    string Title,
    string Subtitle,
    string? Url,
    DateTime CreatedAt);

/// <summary>Respuesta de la búsqueda global agrupada en una lista.</summary>
public record SearchResultsDto(string Query, int Total, IReadOnlyList<SearchResultDto> Results);

/// <summary>Unidad con la cantidad de apuntes aprobados disponibles.</summary>
public record SubjectUnitDto(
    Guid Id,
    int UnitNumber,
    string Title,
    int ResourceCount);

/// <summary>Materia vinculada como correlativa previa o posterior.</summary>
public record RelatedSubjectDto(
    Guid Id,
    string Name,
    string Code,
    int Year,
    bool IsApproved,
    bool IsMine);

/// <summary>Opción de materia electiva disponible para cubrir Electiva I, II o III.</summary>
public record ElectiveOptionDto(
    string Key,
    string Code,
    string Name,
    int WeeklyHours);

/// <summary>Vista completa de una materia con métricas, correlativas y progreso del alumno.</summary>
public record SubjectOverviewDto(
    Guid Id,
    string Name,
    string Code,
    int Year,
    bool IsMine,
    bool IsApproved,
    int? Grade,
    int ResourceCount,
    int ExamCount,
    int GuideCount,
    int MyCompletedGuides,
    int MyExamAttempts,
    IReadOnlyList<SubjectUnitDto> Units,
    IReadOnlyList<RelatedSubjectDto> Prerequisites,
    IReadOnlyList<RelatedSubjectDto> Unlocks,
    IReadOnlyList<ElectiveOptionDto> ElectiveOptions);
