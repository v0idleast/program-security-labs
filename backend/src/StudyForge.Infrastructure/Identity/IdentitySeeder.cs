using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Infrastructure.Identity;

/// <summary>Creates the roles and, when configured, the first administrator account.</summary>
public static class IdentitySeeder
{
    public static async Task SeedIdentityAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentitySeeder));

        foreach (var role in UserRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole<Guid>(role)), $"create role {role}");
            }
        }

        var admin = provider.GetRequiredService<IOptions<AdminSeedOptions>>().Value;
        if (string.IsNullOrWhiteSpace(admin.Email) || string.IsNullOrWhiteSpace(admin.Password))
        {
            logger.LogInformation("No initial administrator configured (SeedAdmin:Email / SeedAdmin:Password); skipping.");
            return;
        }

        if (await userManager.FindByEmailAsync(admin.Email) is { } existing)
        {
            // Anybody can register any email first, so an existing account is never made an administrator.
            if (!await userManager.IsInRoleAsync(existing, UserRoles.Admin))
            {
                logger.LogWarning("SeedAdmin:Email belongs to an ordinary account, which is not made an administrator. Choose another email.");
            }

            return;
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = admin.Email,
            Email = admin.Email,
            DisplayName = admin.DisplayName,
            CreatedAt = provider.GetRequiredService<IClock>().UtcNow,
        };
        var db = provider.GetRequiredService<StudyForgeDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        provider.GetRequiredService<AuditTrail>().Record(null, AuditAction.Register, AuditTarget.User, user.Id, "Administrator created from the server's configuration");
        EnsureSucceeded(await userManager.CreateAsync(user, admin.Password), "create the initial administrator");
        EnsureSucceeded(await userManager.AddToRoleAsync(user, UserRoles.Admin), "assign the Admin role");
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Initial administrator {AccountId} created.", user.Id);
    }

    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Identity seeding failed to {action}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }
}
