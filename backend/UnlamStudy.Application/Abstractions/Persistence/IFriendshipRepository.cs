using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Application.Abstractions.Persistence;

/// <summary>Acceso a la persistencia de relaciones y solicitudes de amistad.</summary>
public interface IFriendshipRepository
{
    Task<Friendship?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Friendship?> GetBetweenAsync(Guid userAId, Guid userBId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Friendship>> GetForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Friendship>> GetAcceptedForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Friendship>> GetPendingForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Friendship>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<int> CountPendingIncomingAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(Friendship friendship, CancellationToken cancellationToken = default);

    void Update(Friendship friendship);

    void Remove(Friendship friendship);
}
