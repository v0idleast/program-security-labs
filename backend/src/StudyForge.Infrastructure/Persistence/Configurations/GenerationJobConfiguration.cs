using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class GenerationJobConfiguration : IEntityTypeConfiguration<GenerationJob>
{
    public void Configure(EntityTypeBuilder<GenerationJob> builder)
    {
        builder.ToTable("GenerationJobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(j => j.Provider).HasConversion<string>().HasMaxLength(20);
        builder.Property(j => j.RequestedGenerator).HasConversion<string>().HasMaxLength(20);
        builder.Property(j => j.Model).HasMaxLength(GenerationJob.ModelMaxLength);
        builder.Property(j => j.FallbackReason).HasMaxLength(GenerationJob.MessageMaxLength);
        builder.Property(j => j.ErrorMessage).HasMaxLength(GenerationJob.MessageMaxLength);
        builder.PrimitiveCollection(j => j.Kinds).HasField("_kinds").UsePropertyAccessMode(PropertyAccessMode.Field)
            .ElementType(e => e.HasConversion<string>());
        // Sortable integer, so "since midnight" and "oldest first" run in SQL.
        builder.Property(j => j.CreatedAt).HasConversion(new DateTimeOffsetToBinaryConverter());
        builder.Property(j => j.Version).IsConcurrencyToken();
        builder.Ignore(j => j.IsActive);
        builder.Ignore(j => j.TotalCards);
        builder.Ignore(j => j.RemainingCards);

        // One waiting or running job per student, even when two requests arrive together.
        builder.HasIndex(j => j.UserId, "IX_GenerationJobs_OneActivePerUser").IsUnique().HasFilter("\"Status\" IN ('Queued', 'Running')");
        builder.HasIndex(j => new { j.UserId, j.CreatedAt });
        builder.HasIndex(j => j.DocumentId);

        // A job outlives its document, so deleting material does not give back used quota.
        builder.HasOne<Document>().WithMany().HasForeignKey(j => j.DocumentId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(j => j.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
