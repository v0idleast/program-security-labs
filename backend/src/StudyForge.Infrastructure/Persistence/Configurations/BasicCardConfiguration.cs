using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Cards;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class BasicCardConfiguration : IEntityTypeConfiguration<BasicCard>
{
    public void Configure(EntityTypeBuilder<BasicCard> builder)
    {
        builder.Property(c => c.Question).HasColumnName(CardConfiguration.QuestionColumn).HasMaxLength(BasicCard.QuestionMaxLength);
        builder.Property(c => c.Answer).HasMaxLength(BasicCard.AnswerMaxLength);
    }
}
