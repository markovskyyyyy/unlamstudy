using UnlamStudy.Application.Dtos.Subjects;

namespace UnlamStudy.Application.Abstractions.Services;

/// <summary>Casos de uso para la votación anónima de dificultad y modalidad por materia.</summary>
public interface ISubjectVoteService
{
    /// <summary>
    /// Devuelve los agregados anónimos de votos de una materia (o de cada electiva si es
    /// Electiva I/II/III). Solo incluye <c>MyVote</c> cuando se indica el usuario autenticado.
    /// </summary>
    Task<SubjectVotesDto> GetBySubjectAsync(
        Guid subjectId,
        Guid? currentUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Crea o actualiza el voto del usuario autenticado evitando duplicados.</summary>
    Task<SubjectVotesDto> UpsertVoteAsync(
        Guid userId,
        Guid subjectId,
        UpsertSubjectVoteRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>Elimina el voto del usuario autenticado (operación idempotente).</summary>
    Task<SubjectVotesDto> DeleteVoteAsync(
        Guid userId,
        Guid subjectId,
        string? electiveKey = null,
        CancellationToken cancellationToken = default);
}
