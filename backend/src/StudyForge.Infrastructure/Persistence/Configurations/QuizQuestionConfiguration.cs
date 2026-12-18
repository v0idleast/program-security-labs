using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Infrastructure.Persistence.Configurations;

/// <summary>Maps the question hierarchy to one <c>QuizQuestions</c> table, like <see cref="CardConfiguration"/>.</summary>
internal sealed class QuizQuestionConfiguration :
    IEntityTypeConfiguration<QuizQuestion>,
    IEntityTypeConfiguration<TypedQuestion>,
    IEntityTypeConfiguration<ClozeQuestion>,
    IEntityTypeConfiguration<ChoiceQuestion>
{
    private const string DiscriminatorProperty = "QuestionKind";

    public void Configure(EntityTypeBuilder<QuizQuestion> builder)
    {
        builder.ToTable("QuizQuestions");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever();
        builder.HasDiscriminator<string>(DiscriminatorProperty)
            .HasValue<TypedQuestion>(nameof(CardKind.Basic))
            .HasValue<ClozeQuestion>(nameof(CardKind.Cloze))
            .HasValue<ChoiceQuestion>(nameof(CardKind.MultipleChoice));
        builder.Property(DiscriminatorProperty).HasColumnName("Kind").HasMaxLength(20);

        builder.Property(q => q.Prompt).HasMaxLength(ClozeCard.TextMaxLength);
        builder.Property(q => q.Explanation).HasMaxLength(Card.ExplanationMaxLength);
        builder.PrimitiveCollection(q => q.GivenAnswers).HasField("_given").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(q => q.Kind);
        builder.Ignore(q => q.Options);
        builder.Ignore(q => q.Hints);
        builder.Ignore(q => q.CorrectAnswers);
        builder.Ignore(q => q.IsErased);

        builder.HasIndex(q => new { q.QuizId, q.Order }).IsUnique();
        // The verdict outlives the card; the texts are erased by the application (Quiz.EraseDeletedCards).
        builder.HasOne<Card>().WithMany().HasForeignKey(q => q.CardId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<TypedQuestion> builder) =>
        builder.Property(q => q.Expected).HasMaxLength(BasicCard.AnswerMaxLength);

    public void Configure(EntityTypeBuilder<ClozeQuestion> builder) =>
        builder.Property(q => q.Text).HasMaxLength(ClozeCard.TextMaxLength);

    public void Configure(EntityTypeBuilder<ChoiceQuestion> builder)
    {
        // "Options" is ignored on the base class, so the private list itself is mapped.
        builder.PrimitiveCollection<List<string>>("_options").HasColumnName("Options");
    }
}
