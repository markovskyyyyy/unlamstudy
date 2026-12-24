using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class UserSubjectRepository : IUserSubjectRepository
{
    private readonly ApplicationDbContext _context;

    public UserSubjectRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IReadOnlyList<UserSubject>> GetByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await _context.UserSubjects
            .Where(userSubject => userSubject.UserId == userId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UserSubject>> GetByUsersAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return Array.Empty<UserSubject>();
        }

        return await _context.UserSubjects
            .AsNoTracking()
            .Where(userSubject => ids.Contains(userSubject.UserId))
            .ToListAsync(cancellationToken);
    }

    public Task<UserSubject?> GetAsync(
        Guid userId,
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        _context.UserSubjects
            .FirstOrDefaultAsync(
                userSubject => userSubject.UserId == userId && userSubject.SubjectId == subjectId,
                cancellationToken);

    public async Task AddAsync(UserSubject userSubject, CancellationToken cancellationToken = default) =>
        await _context.UserSubjects.AddAsync(userSubject, cancellationToken);

    public Task RemoveAsync(UserSubject userSubject, CancellationToken cancellationToken = default)
    {
        _context.UserSubjects.Remove(userSubject);
        return Task.CompletedTask;
    }
}
