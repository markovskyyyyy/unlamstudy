using Microsoft.EntityFrameworkCore;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Domain.Entities;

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

    public DbSet<Unit> Units => Set<Unit>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<NoteEditProposal> NoteEditProposals => Set<NoteEditProposal>();

    public DbSet<UnitProposal> UnitProposals => Set<UnitProposal>();

    public DbSet<Exam> Exams => Set<Exam>();

    public DbSet<StudyGuide> StudyGuides => Set<StudyGuide>();

    public DbSet<UserSubject> UserSubjects => Set<UserSubject>();

    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();

    public DbSet<GuideCompletion> GuideCompletions => Set<GuideCompletion>();

    public DbSet<AuthChallenge> AuthChallenges => Set<AuthChallenge>();

    public DbSet<OtpRequestLog> OtpRequestLogs => Set<OtpRequestLog>();

    public DbSet<Friendship> Friendships => Set<Friendship>();

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
