using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Infrastructure.Persistence.Configurations;

public class SubjectPrerequisiteConfiguration : IEntityTypeConfiguration<SubjectPrerequisite>
{
    public void Configure(EntityTypeBuilder<SubjectPrerequisite> builder)
    {
        builder.ToTable("SubjectPrerequisites");

        builder.HasKey(prerequisite => prerequisite.Id);

        builder.Property(prerequisite => prerequisite.SubjectId)
            .IsRequired();

        builder.Property(prerequisite => prerequisite.PrerequisiteSubjectId)
            .IsRequired();

        builder.HasIndex(prerequisite => new { prerequisite.SubjectId, prerequisite.PrerequisiteSubjectId })
            .IsUnique()
            .HasDatabaseName("IX_SubjectPrerequisites_SubjectId_PrerequisiteSubjectId");

        builder.HasIndex(prerequisite => prerequisite.PrerequisiteSubjectId);

        builder.HasOne<Subject>()
            .WithMany()
            .HasForeignKey(prerequisite => prerequisite.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Subject>()
            .WithMany()
            .HasForeignKey(prerequisite => prerequisite.PrerequisiteSubjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
