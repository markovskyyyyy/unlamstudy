using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Acceso a la persistencia de los votos anónimos de dificultad y modalidad por materia.</summary>
public interface ISubjectVoteRepository
{
    Task<IReadOnlyList<SubjectVote>> GetBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SubjectVote>> GetByElectiveKeysAsync(
        IEnumerable<string> electiveKeys,
        CancellationToken cancellationToken = default);

    Task<SubjectVote?> GetByUserAndSubjectAsync(
        Guid userId,
        Guid subjectId,
        CancellationToken cancellationToken = default);

    Task<SubjectVote?> GetByUserAndElectiveAsync(
        Guid userId,
        string electiveKey,
        CancellationToken cancellationToken = default);

    Task AddAsync(SubjectVote vote, CancellationToken cancellationToken = default);

    void Update(SubjectVote vote);

    void Remove(SubjectVote vote);
}
