using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Infrastructure.Persistence.Configurations;

public class AuthChallengeConfiguration : IEntityTypeConfiguration<AuthChallenge>
{
    public void Configure(EntityTypeBuilder<AuthChallenge> builder)
    {
        builder.ToTable("AuthChallenges");

        builder.HasKey(challenge => challenge.Id);

        builder.Property(challenge => challenge.Id)
            .HasMaxLength(128);

        builder.Property(challenge => challenge.Purpose)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(challenge => challenge.Email)
            .IsRequired()
            .HasMaxLength(AuthChallenge.MaxEmailLength);

        builder.Property(challenge => challenge.CodeHash)
            .IsRequired()
            .HasMaxLength(AuthChallenge.MaxCodeHashLength);

        builder.Property(challenge => challenge.PasswordHash)
            .HasMaxLength(AuthChallenge.MaxPasswordHashLength);

        builder.Property(challenge => challenge.FullName)
            .HasMaxLength(AuthChallenge.MaxFullNameLength);

        builder.Property(challenge => challenge.IpAddress)
            .HasMaxLength(AuthChallenge.MaxIpAddressLength);

        builder.Property(challenge => challenge.CreatedAt)
            .IsRequired();

        builder.Property(challenge => challenge.ExpiresAt)
            .IsRequired();

        builder.Property(challenge => challenge.LastSentAt)
            .IsRequired();

        builder.Property(challenge => challenge.AttemptCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(challenge => challenge.MaxAttempts)
            .IsRequired();

        // En PostgreSQL se mapea a la columna de sistema xmin: no requiere migración.
        builder.Property(challenge => challenge.RowVersion)
            .IsRowVersion();

        builder.HasIndex(challenge => challenge.Email);
        builder.HasIndex(challenge => challenge.ExpiresAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(challenge => challenge.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
