using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Reviews;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class ReviewLogConfiguration : IEntityTypeConfiguration<ReviewLog>
{
    public void Configure(EntityTypeBuilder<ReviewLog> builder)
    {
        builder.ToTable("ReviewLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        // Sortable integer, so "reviews since midnight" and later statistics run in SQL.
        builder.Property(l => l.ReviewedAt).HasConversion(new DateTimeOffsetToBinaryConverter());
        builder.Property(l => l.Scheduler).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(l => new { l.UserId, l.ReviewedAt });
        builder.HasIndex(l => l.CardId);

        // Study history outlives cards and decks: deleting them only clears the links.
        builder.HasOne<Card>().WithMany().HasForeignKey(l => l.CardId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Deck>().WithMany().HasForeignKey(l => l.DeckId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
