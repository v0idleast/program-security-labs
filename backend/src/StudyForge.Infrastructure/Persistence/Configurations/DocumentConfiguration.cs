using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.FileName).HasMaxLength(Document.FileNameMaxLength).IsRequired();
        builder.Property(d => d.FileType).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.StorageKey).HasMaxLength(Document.StorageKeyMaxLength).IsRequired();
        builder.Property(d => d.ErrorMessage).HasMaxLength(Document.ErrorMessageMaxLength);
        builder.Ignore(d => d.IsProcessing);

        builder.HasIndex(d => d.DeckId);
        builder.HasIndex(d => d.Status);
        builder.HasOne<Deck>().WithMany().HasForeignKey(d => d.DeckId).OnDelete(DeleteBehavior.Cascade);
    }
}
