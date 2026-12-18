using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Groups;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class StudyGroupConfiguration : IEntityTypeConfiguration<StudyGroup>
{
    public void Configure(EntityTypeBuilder<StudyGroup> builder)
    {
        builder.ToTable("StudyGroups");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Name).HasMaxLength(StudyGroup.NameMaxLength).IsRequired();
        builder.Property(g => g.JoinCode).HasMaxLength(JoinCode.Length).IsRequired();
        builder.Property(g => g.Version).IsConcurrencyToken();
        builder.HasIndex(g => g.JoinCode).IsUnique();

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(g => g.OwnerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(g => g.Members).WithOne().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(g => g.Members).HasField("_members").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(g => g.SharedDecks).WithOne().HasForeignKey(s => s.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(g => g.SharedDecks).HasField("_sharedDecks").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
