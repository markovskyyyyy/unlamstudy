using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Exams;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class UserRepository : IUserRepository
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        _context.Users.FirstOrDefaultAsync(user => user.Email == email, cancellationToken);

    public async Task AddAsync(User user, CancellationToken cancellationToken = default) =>
        await _context.Users.AddAsync(user, cancellationToken);

    public void Update(User user) => _context.Users.Update(user);

    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        _context.Users.CountAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> GetTopByReputationAsync(
        int take,
        CancellationToken cancellationToken = default) =>
        await _context.Users
            .AsNoTracking()
            .Where(user => user.ReputationPoints > 0)
            .OrderByDescending(user => user.ReputationPoints)
            .ThenBy(user => user.FullName)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<User>();
        }

        return await _context.Users
            .AsNoTracking()
            .Where(user => idList.Contains(user.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> SearchAsync(
        string query,
        Guid excludeUserId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var trimmed = (query ?? string.Empty).Trim().ToLowerInvariant();
        var normalizedTerm = AnswerNormalizer.Normalize(trimmed);
        if (normalizedTerm.Length == 0)
        {
            return Array.Empty<User>();
        }

        var candidates = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id != excludeUserId)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(user => new { User = user, Rank = MatchRank(user, trimmed, normalizedTerm) })
            .Where(item => item.Rank is not null)
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.User.FullName, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .Select(item => item.User)
            .ToList();
    }

    private static int? MatchRank(User user, string trimmedLower, string normalizedTerm)
    {
        if (string.Equals(user.Email, trimmedLower, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var normalizedName = AnswerNormalizer.Normalize(user.FullName);
        if (normalizedName.StartsWith(normalizedTerm, StringComparison.Ordinal))
        {
            return 0;
        }

        var atIndex = user.Email.IndexOf('@');
        var emailLocal = atIndex > 0 ? user.Email[..atIndex].ToLowerInvariant() : user.Email.ToLowerInvariant();

        if (emailLocal.StartsWith(trimmedLower, StringComparison.Ordinal) ||
            normalizedName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(word => word.StartsWith(normalizedTerm, StringComparison.Ordinal)))
        {
            return 1;
        }

        if (normalizedName.Contains(normalizedTerm, StringComparison.Ordinal) ||
            emailLocal.Contains(trimmedLower, StringComparison.Ordinal))
        {
            return 2;
        }

        return null;
    }
}
