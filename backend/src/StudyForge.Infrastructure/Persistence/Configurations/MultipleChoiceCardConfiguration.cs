using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Cards;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class MultipleChoiceCardConfiguration : IEntityTypeConfiguration<MultipleChoiceCard>
{
    public void Configure(EntityTypeBuilder<MultipleChoiceCard> builder)
    {
        builder.Property(c => c.Question).HasColumnName(CardConfiguration.QuestionColumn).HasMaxLength(MultipleChoiceCard.QuestionMaxLength);
        builder.PrimitiveCollection(c => c.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(c => c.CorrectOption);
    }
}
