using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class FriendshipRepository : IFriendshipRepository
{
    private readonly ApplicationDbContext _context;

    public FriendshipRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<Friendship?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Friendships.FirstOrDefaultAsync(friendship => friendship.Id == id, cancellationToken);

    public Task<Friendship?> GetBetweenAsync(
        Guid userAId,
        Guid userBId,
        CancellationToken cancellationToken = default)
    {
        var (lowUserId, highUserId) = Friendship.OrderPair(userAId, userBId);

        return _context.Friendships.FirstOrDefaultAsync(
            friendship => friendship.LowUserId == lowUserId && friendship.HighUserId == highUserId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Friendship>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await _context.Friendships
            .AsNoTracking()
            .Where(friendship => friendship.RequesterId == userId || friendship.AddresseeId == userId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Friendship>> GetAcceptedForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await _context.Friendships
            .AsNoTracking()
            .Where(friendship =>
                friendship.Status == FriendshipStatus.Accepted &&
                (friendship.RequesterId == userId || friendship.AddresseeId == userId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Friendship>> GetPendingForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await _context.Friendships
            .AsNoTracking()
            .Where(friendship =>
                friendship.Status == FriendshipStatus.Pending &&
                (friendship.RequesterId == userId || friendship.AddresseeId == userId))
            .OrderByDescending(friendship => friendship.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Friendship>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<Friendship>();
        }

        return await _context.Friendships
            .AsNoTracking()
            .Where(friendship => idList.Contains(friendship.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountPendingIncomingAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _context.Friendships.CountAsync(
            friendship => friendship.AddresseeId == userId && friendship.Status == FriendshipStatus.Pending,
            cancellationToken);

    public async Task AddAsync(Friendship friendship, CancellationToken cancellationToken = default) =>
        await _context.Friendships.AddAsync(friendship, cancellationToken);

    public void Update(Friendship friendship) => _context.Friendships.Update(friendship);

    public void Remove(Friendship friendship) => _context.Friendships.Remove(friendship);
}
