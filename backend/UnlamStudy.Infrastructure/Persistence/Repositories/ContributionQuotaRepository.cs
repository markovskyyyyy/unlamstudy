using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Infrastructure.Persistence;

namespace UnlamStudy.Infrastructure.Persistence.Repositories;

public class ContributionQuotaRepository : IContributionQuotaRepository
{
    private readonly ApplicationDbContext _context;

    public ContributionQuotaRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<int> CountContributionsSinceAsync(
        Guid userId,
        DateTime sinceUtc,
        CancellationToken cancellationToken = default)
    {
        var resources = await _context.Resources.CountAsync(
            resource => resource.UploadedById == userId && resource.CreatedAt >= sinceUtc,
            cancellationToken);
        var noteProposals = await _context.NoteEditProposals.CountAsync(
            proposal => proposal.AuthorId == userId && proposal.CreatedAt >= sinceUtc,
            cancellationToken);
        var exams = await _context.Exams.CountAsync(
            exam => exam.UploadedById == userId && exam.CreatedAt >= sinceUtc,
            cancellationToken);
        var guides = await _context.StudyGuides.CountAsync(
            guide => guide.UploadedById == userId && guide.CreatedAt >= sinceUtc,
            cancellationToken);
        var unitProposals = await _context.UnitProposals.CountAsync(
            proposal => proposal.AuthorId == userId && proposal.CreatedAt >= sinceUtc,
            cancellationToken);

        return resources + noteProposals + exams + guides + unitProposals;
    }
}
