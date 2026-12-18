using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudyForge.Domain.Auditing;

namespace StudyForge.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="AuditEntry"/>. No foreign keys: the log outlives what it is about.</summary>
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Outcome).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.TargetType).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Details).HasMaxLength(AuditEntry.DetailsMaxLength);

        // Sortable integer, so "newest first" and date filters run in SQL.
        builder.Property(e => e.Timestamp).HasConversion(new DateTimeOffsetToBinaryConverter());
        builder.HasIndex(e => e.Timestamp);
        builder.HasIndex(e => e.ActorId);
        builder.HasIndex(e => e.TargetId);
    }
}
