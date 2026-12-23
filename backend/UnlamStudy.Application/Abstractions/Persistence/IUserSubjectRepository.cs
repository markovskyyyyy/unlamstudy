using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Acceso a la persistencia de las materias que cursa cada usuario.</summary>
public interface IUserSubjectRepository
{
    /// <summary>Devuelve las materias del usuario con su estado de cursada y aprobación.</summary>
    Task<IReadOnlyList<UserSubject>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Devuelve las materias registradas para un conjunto de usuarios.</summary>
    Task<IReadOnlyList<UserSubject>> GetByUsersAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<UserSubject?> GetAsync(Guid userId, Guid subjectId, CancellationToken cancellationToken = default);

    Task AddAsync(UserSubject userSubject, CancellationToken cancellationToken = default);

    Task RemoveAsync(UserSubject userSubject, CancellationToken cancellationToken = default);
}
