using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps the card hierarchy to one <c>Cards</c> table (table-per-hierarchy) with the discriminator
/// column <c>Kind</c>. Basic and multiple-choice cards share the <c>Question</c> column.
/// </summary>
internal sealed class CardConfiguration : IEntityTypeConfiguration<Card>
{
    public const string QuestionColumn = "Question";

    /// <summary>Shadow discriminator; the CLR property <see cref="Card.Kind"/> is computed by each subclass.</summary>
    private const string DiscriminatorProperty = "CardKind";

    public void Configure(EntityTypeBuilder<Card> builder)
    {
        builder.ToTable("Cards");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Ignore(c => c.Kind);
        builder.HasDiscriminator<string>(DiscriminatorProperty)
            .HasValue<BasicCard>(nameof(CardKind.Basic))
            .HasValue<ClozeCard>(nameof(CardKind.Cloze))
            .HasValue<MultipleChoiceCard>(nameof(CardKind.MultipleChoice));
        builder.Property(DiscriminatorProperty).HasColumnName("Kind").HasMaxLength(20);

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.StatusBeforeSuspension).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Origin).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Provider).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Model).HasMaxLength(GenerationJob.ModelMaxLength);
        builder.Property(c => c.Explanation).HasMaxLength(Card.ExplanationMaxLength);
        builder.Ignore(c => c.Front);
        builder.Ignore(c => c.Back);
        builder.Ignore(c => c.IsReviewable);
        builder.Ignore(c => c.IsAccepted);

        builder.HasIndex(c => new { c.DeckId, c.Status });
        builder.HasOne<Deck>().WithMany().HasForeignKey(c => c.DeckId).OnDelete(DeleteBehavior.Cascade);
        // A generated card outlives its source: deleting the document only clears the link.
        builder.HasOne<Chunk>().WithMany().HasForeignKey(c => c.ChunkId).OnDelete(DeleteBehavior.SetNull);
    }
}
