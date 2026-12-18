using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Groups;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class SharedDeckConfiguration : IEntityTypeConfiguration<SharedDeck>
{
    public void Configure(EntityTypeBuilder<SharedDeck> builder)
    {
        builder.ToTable("SharedDecks");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasIndex(s => new { s.GroupId, s.DeckId }).IsUnique();

        // Deleting the deck ends its sharing.
        builder.HasOne<Deck>().WithMany().HasForeignKey(s => s.DeckId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Cascade);
    }
}
