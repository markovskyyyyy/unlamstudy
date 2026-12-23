using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UnlamStudy.Domain.Entities;

namespace UnlamStudy.Infrastructure.Persistence.Configurations;

public class FriendshipConfiguration : IEntityTypeConfiguration<Friendship>
{
    public void Configure(EntityTypeBuilder<Friendship> builder)
    {
        builder.ToTable("Friendships");

        builder.HasKey(friendship => friendship.Id);

        builder.Property(friendship => friendship.RequesterId)
            .IsRequired();

        builder.Property(friendship => friendship.AddresseeId)
            .IsRequired();

        builder.Property(friendship => friendship.LowUserId)
            .IsRequired();

        builder.Property(friendship => friendship.HighUserId)
            .IsRequired();

        builder.Property(friendship => friendship.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(friendship => friendship.CreatedAt)
            .IsRequired();

        builder.Property(friendship => friendship.RespondedAt);

        builder.Ignore(friendship => friendship.IsPending);
        builder.Ignore(friendship => friendship.IsAccepted);

        // Garantiza un único registro por par de usuarios sin importar quién envió la solicitud.
        builder.HasIndex(friendship => new { friendship.LowUserId, friendship.HighUserId })
            .IsUnique()
            .HasDatabaseName("IX_Friendships_LowUserId_HighUserId");

        builder.HasIndex(friendship => new { friendship.AddresseeId, friendship.Status });
        builder.HasIndex(friendship => new { friendship.RequesterId, friendship.Status });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(friendship => friendship.RequesterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(friendship => friendship.AddresseeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
