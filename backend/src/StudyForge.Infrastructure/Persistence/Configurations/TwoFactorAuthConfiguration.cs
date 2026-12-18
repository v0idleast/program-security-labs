using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Configurations;

internal sealed class TwoFactorAuthConfiguration : IEntityTypeConfiguration<TwoFactorAuth>
{
    public void Configure(EntityTypeBuilder<TwoFactorAuth> builder)
    {
        builder.ToTable("TwoFactorAuths");
        builder.HasKey(t => t.UserId);
        builder.Property(t => t.UserId).ValueGeneratedNever();
        builder.Property(t => t.ProtectedSecret).HasMaxLength(1000).IsRequired();
        builder.PrimitiveCollection(t => t.RecoveryCodeHashes).HasField("_recoveryCodeHashes").UsePropertyAccessMode(PropertyAccessMode.Field);
        // Of two sign-ins with the same code at the same moment only the first one is saved.
        builder.Property(t => t.Version).IsConcurrencyToken();
        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<TwoFactorAuth>(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
