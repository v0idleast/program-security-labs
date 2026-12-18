using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Quizzes;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.ToTable("Quizzes");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever();
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        // Sortable integer, so "newest first" runs in SQL.
        builder.Property(q => q.CreatedAt).HasConversion(new DateTimeOffsetToBinaryConverter());
        builder.Property(q => q.Version).IsConcurrencyToken();
        builder.Ignore(q => q.ExpiresAt);
        builder.Ignore(q => q.Percent);

        // One open quiz per student and deck, even when two requests arrive together.
        builder.HasIndex(q => new { q.UserId, q.DeckId }, "IX_Quizzes_OneOpenPerDeck").IsUnique().HasFilter("\"Status\" = 'InProgress'");
        builder.HasIndex(q => new { q.DeckId, q.UserId, q.CreatedAt });

        builder.HasMany(q => q.Questions).WithOne().HasForeignKey(q => q.QuizId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(q => q.Questions).HasField("_questions").UsePropertyAccessMode(PropertyAccessMode.Field);
        // Results outlive the deck; DeckRepository removes questions and unfinished quizzes when it deletes one.
        builder.HasOne<Deck>().WithMany().HasForeignKey(q => q.DeckId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(q => q.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
