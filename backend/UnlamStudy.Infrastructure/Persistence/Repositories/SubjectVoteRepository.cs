using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class SubjectVoteRepository : ISubjectVoteRepository
{
    private readonly ApplicationDbContext _context;

    public SubjectVoteRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IReadOnlyList<SubjectVote>> GetBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await _context.SubjectVotes
            .AsNoTracking()
            .Where(vote => vote.SubjectId == subjectId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SubjectVote>> GetByElectiveKeysAsync(
        IEnumerable<string> electiveKeys,
        CancellationToken cancellationToken = default)
    {
        var keys = electiveKeys
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Select(key => key.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (keys.Count == 0)
        {
            return Array.Empty<SubjectVote>();
        }

        return await _context.SubjectVotes
            .AsNoTracking()
            .Where(vote => vote.ElectiveKey != null && keys.Contains(vote.ElectiveKey))
            .ToListAsync(cancellationToken);
    }

    public Task<SubjectVote?> GetByUserAndSubjectAsync(
        Guid userId,
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        _context.SubjectVotes
            .FirstOrDefaultAsync(
                vote => vote.UserId == userId && vote.SubjectId == subjectId,
                cancellationToken);

    public Task<SubjectVote?> GetByUserAndElectiveAsync(
        Guid userId,
        string electiveKey,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = electiveKey.Trim().ToLowerInvariant();
        return _context.SubjectVotes
            .FirstOrDefaultAsync(
                vote => vote.UserId == userId && vote.ElectiveKey == normalizedKey,
                cancellationToken);
    }

    public async Task AddAsync(SubjectVote vote, CancellationToken cancellationToken = default) =>
        await _context.SubjectVotes.AddAsync(vote, cancellationToken);

    public void Update(SubjectVote vote) => _context.SubjectVotes.Update(vote);

    public void Remove(SubjectVote vote) => _context.SubjectVotes.Remove(vote);
}
