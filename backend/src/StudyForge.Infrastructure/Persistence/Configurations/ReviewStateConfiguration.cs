using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Reviews;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class ReviewStateConfiguration : IEntityTypeConfiguration<ReviewState>
{
    public void Configure(EntityTypeBuilder<ReviewState> builder)
    {
        builder.ToTable("ReviewStates");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasIndex(s => s.CardId).IsUnique();
        // Stored as a sortable integer so SQLite can filter and order by due date in SQL (all values are UTC).
        builder.Property(s => s.DueAt).HasConversion(new DateTimeOffsetToBinaryConverter());
        builder.HasIndex(s => s.DueAt);
        builder.Property(s => s.Version).IsConcurrencyToken();
        builder.Ignore(s => s.Scheduling);

        builder.HasOne<Card>().WithOne().HasForeignKey<ReviewState>(s => s.CardId).OnDelete(DeleteBehavior.Cascade);
    }
}
