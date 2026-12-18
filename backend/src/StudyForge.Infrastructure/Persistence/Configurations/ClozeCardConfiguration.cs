using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Cards;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class ClozeCardConfiguration : IEntityTypeConfiguration<ClozeCard>
{
    public void Configure(EntityTypeBuilder<ClozeCard> builder)
    {
        builder.Property(c => c.Text).HasColumnName("ClozeText").HasMaxLength(ClozeCard.TextMaxLength);
        builder.Ignore(c => c.Gaps);
    }
}
