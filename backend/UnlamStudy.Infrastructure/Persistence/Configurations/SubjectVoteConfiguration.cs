using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Infrastructure.Persistence.Configurations;

public class SubjectVoteConfiguration : IEntityTypeConfiguration<SubjectVote>
{
    public void Configure(EntityTypeBuilder<SubjectVote> builder)
    {
        builder.ToTable("SubjectVotes", table =>
        {
            table.HasCheckConstraint(
                "CK_SubjectVotes_Difficulty_Range",
                "\"Difficulty\" >= 1 AND \"Difficulty\" <= 6");
            table.HasCheckConstraint(
                "CK_SubjectVotes_SingleTarget",
                "(\"SubjectId\" IS NOT NULL AND \"ElectiveKey\" IS NULL) OR (\"SubjectId\" IS NULL AND \"ElectiveKey\" IS NOT NULL)");
        });

        builder.HasKey(vote => vote.Id);

        builder.Property(vote => vote.UserId)
            .IsRequired();

        builder.Property(vote => vote.SubjectId);

        builder.Property(vote => vote.ElectiveKey)
            .HasMaxLength(SubjectVote.MaxElectiveKeyLength);

        builder.Property(vote => vote.Difficulty)
            .IsRequired();

        builder.Property(vote => vote.RecommendedModality)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(vote => vote.CreatedAt)
            .IsRequired();

        builder.Property(vote => vote.UpdatedAt)
            .IsRequired();

        // Un único voto por usuario y materia regular.
        builder.HasIndex(vote => new { vote.UserId, vote.SubjectId })
            .IsUnique()
            .HasFilter("\"SubjectId\" IS NOT NULL")
            .HasDatabaseName("IX_SubjectVotes_UserId_SubjectId");

        // Un único voto por usuario y electiva específica (diferencia incluso las que comparten código).
        builder.HasIndex(vote => new { vote.UserId, vote.ElectiveKey })
            .IsUnique()
            .HasFilter("\"ElectiveKey\" IS NOT NULL")
            .HasDatabaseName("IX_SubjectVotes_UserId_ElectiveKey");

        builder.HasIndex(vote => vote.SubjectId);
        builder.HasIndex(vote => vote.ElectiveKey);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(vote => vote.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Subject>()
            .WithMany()
            .HasForeignKey(vote => vote.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
