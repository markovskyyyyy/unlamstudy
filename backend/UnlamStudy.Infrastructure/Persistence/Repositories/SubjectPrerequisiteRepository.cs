using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class SubjectPrerequisiteRepository : ISubjectPrerequisiteRepository
{
    private readonly ApplicationDbContext _context;

    public SubjectPrerequisiteRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IReadOnlyList<SubjectPrerequisite>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _context.SubjectPrerequisites
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SubjectPrerequisite>> GetPrerequisitesForSubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await _context.SubjectPrerequisites
            .AsNoTracking()
            .Where(prerequisite => prerequisite.SubjectId == subjectId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SubjectPrerequisite>> GetUnlockedBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await _context.SubjectPrerequisites
            .AsNoTracking()
            .Where(prerequisite => prerequisite.PrerequisiteSubjectId == subjectId)
            .ToListAsync(cancellationToken);

    public async Task AddRangeAsync(
        IEnumerable<SubjectPrerequisite> prerequisites,
        CancellationToken cancellationToken = default) =>
        await _context.SubjectPrerequisites.AddRangeAsync(prerequisites, cancellationToken);

    public void RemoveRange(IEnumerable<SubjectPrerequisite> prerequisites) =>
        _context.SubjectPrerequisites.RemoveRange(prerequisites);
}
