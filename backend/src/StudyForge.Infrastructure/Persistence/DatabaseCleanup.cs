using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>Deletes rows that would otherwise pile up for ever: old audit entries and refresh tokens that expired long ago.</summary>
public sealed class DatabaseCleanup(StudyForgeDbContext db, AuditSettings settings, IClock clock)
{
    /// <summary>An expired token is kept a little longer, in case somebody looks into a problem.</summary>
    public static readonly TimeSpan KeepExpiredTokens = TimeSpan.FromDays(30);

    private const int BatchSize = 500;

    /// <returns>Number of deleted audit entries and tokens.</returns>
    public async Task<(int AuditEntries, int Tokens)> RunAsync(CancellationToken cancellationToken)
    {
        var oldest = clock.UtcNow.AddDays(-settings.RetentionDays);
        var entries = await db.AuditEntries.Where(e => e.Timestamp < oldest).ExecuteDeleteAsync(cancellationToken);

        // ExpiresAt is stored as text, which SQLite cannot compare.
        var limit = clock.UtcNow - KeepExpiredTokens;
        var expired = (await db.RefreshTokens.Select(t => new { t.Id, t.ExpiresAt }).ToListAsync(cancellationToken))
            .Where(t => t.ExpiresAt < limit)
            .Select(t => t.Id);
        var tokens = 0;
        foreach (var batch in expired.Chunk(BatchSize))
        {
            tokens += await db.RefreshTokens.Where(t => batch.Contains(t.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        return (entries, tokens);
    }
}
