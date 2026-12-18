using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Decks;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class DeckConfiguration : IEntityTypeConfiguration<Deck>
{
    public void Configure(EntityTypeBuilder<Deck> builder)
    {
        builder.ToTable("Decks");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Title).HasMaxLength(Deck.TitleMaxLength).IsRequired();
        builder.Property(d => d.Subject).HasMaxLength(Deck.SubjectMaxLength);
        // Tags are a small list of strings, stored as a JSON array column.
        builder.PrimitiveCollection(d => d.Tags).HasField("_tags").UsePropertyAccessMode(PropertyAccessMode.Field).IsRequired();
        builder.HasIndex(d => new { d.OwnerId, d.IsArchived });
        // One copy of a shared deck per student, even when two requests arrive together.
        builder.HasIndex(d => new { d.OwnerId, d.SourceDeckId }).IsUnique().HasFilter("\"SourceDeckId\" IS NOT NULL");

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Deck>().WithMany().HasForeignKey(d => d.SourceDeckId).OnDelete(DeleteBehavior.SetNull);
    }
}
