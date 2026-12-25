using System.ComponentModel.DataAnnotations;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Application.Dtos.Subjects;

/// <summary>Solicitud para crear o actualizar el voto anónimo del usuario autenticado.</summary>
public record UpsertSubjectVoteRequestDto(
    [Range(
        SubjectVote.MinimumDifficulty,
        SubjectVote.MaximumDifficulty,
        ErrorMessage = "La dificultad debe ser un número entero entre 1 (Fácil) y 6 (Difícil).")]
    int Difficulty,
    RecommendedModality RecommendedModality,
    string? ElectiveKey = null);

/// <summary>Voto del propio usuario autenticado. Nunca incluye información de otros estudiantes.</summary>
public record MySubjectVoteDto(
    int Difficulty,
    RecommendedModality RecommendedModality,
    DateTime UpdatedAt);

/// <summary>Cantidad de votos registrados para un nivel de dificultad (1 a 6).</summary>
public record DifficultyCountDto(int Level, int Count);

/// <summary>Cantidad de votos registrados para una modalidad recomendada.</summary>
public record ModalityCountDto(RecommendedModality Modality, int Count);

/// <summary>
/// Resumen agregado y anónimo de votos de una materia o electiva específica.
/// No expone identificadores ni datos de los votantes.
/// </summary>
public record VoteSummaryDto(
    int TotalVotes,
    double? AverageDifficulty,
    RecommendedModality? RecommendedModality,
    IReadOnlyList<DifficultyCountDto> DifficultyDistribution,
    IReadOnlyList<ModalityCountDto> ModalityDistribution,
    MySubjectVoteDto? MyVote);

/// <summary>Resumen agregado de votos para una de las materias electivas posibles.</summary>
public record ElectiveVoteSummaryDto(
    string Key,
    string Code,
    string Name,
    int WeeklyHours,
    VoteSummaryDto Votes);

/// <summary>
/// Respuesta de votación para una materia. En Electiva I/II/III (<see cref="IsElectiveSlot"/> = true),
/// desglosa los votos de forma independiente para cada una de las 5 electivas posibles.
/// </summary>
public record SubjectVotesDto(
    Guid SubjectId,
    string SubjectCode,
    bool IsElectiveSlot,
    VoteSummaryDto? Summary,
    IReadOnlyList<ElectiveVoteSummaryDto> Electives);
