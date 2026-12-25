using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Infrastructure.Persistence;

/// <summary>
/// Contexto de Entity Framework Core para PostgreSQL.
/// Actúa también como unidad de trabajo (<see cref="IUnitOfWork"/>).
/// </summary>
public class ApplicationDbContext : DbContext, IUnitOfWork
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<SubjectPrerequisite> SubjectPrerequisites => Set<SubjectPrerequisite>();

    public DbSet<Unit> Units => Set<Unit>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<NoteEditProposal> NoteEditProposals => Set<NoteEditProposal>();

    public DbSet<UnitProposal> UnitProposals => Set<UnitProposal>();

    public DbSet<Exam> Exams => Set<Exam>();

    public DbSet<StudyGuide> StudyGuides => Set<StudyGuide>();

    public DbSet<UserSubject> UserSubjects => Set<UserSubject>();

    public DbSet<SubjectVote> SubjectVotes => Set<SubjectVote>();

    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();

    public DbSet<GuideCompletion> GuideCompletions => Set<GuideCompletion>();

    public DbSet<AuthChallenge> AuthChallenges => Set<AuthChallenge>();

    public DbSet<OtpRequestLog> OtpRequestLogs => Set<OtpRequestLog>();

public DbSet<Friendship> Friendships => Set<Friendship>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (Database.CurrentTransaction is not null)
        {
            await ExecuteOperationAsync(operation, cancellationToken);
            return;
        }

        var executionStrategy = Database.CreateExecutionStrategy();
        await executionStrategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);

            try
            {
                await ExecuteOperationAsync(operation, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw new ConflictException(
                    "La operación fue modificada por otra solicitud concurrente.",
                    exception);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        });
    }

    private async Task ExecuteOperationAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken)
    {
        try
        {
            await operation(cancellationToken);
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException(
                "La operación fue modificada por otra solicitud concurrente.",
                exception);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
