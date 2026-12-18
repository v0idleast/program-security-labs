using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Domain.Groups;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>
/// EF Core unit of work for StudyForge, including the ASP.NET Core Identity tables.
/// Entity configurations live in <c>Persistence/Configurations</c> and are picked up automatically.
/// </summary>
public sealed class StudyForgeDbContext(DbContextOptions<StudyForgeDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<TwoFactorAuth> TwoFactorAuths => Set<TwoFactorAuth>();

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<Card> Cards => Set<Card>();

    public DbSet<ReviewState> ReviewStates => Set<ReviewState>();

    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<Chunk> Chunks => Set<Chunk>();

    public DbSet<GenerationJob> GenerationJobs => Set<GenerationJob>();

    public DbSet<Quiz> Quizzes => Set<Quiz>();

    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();

    public DbSet<StudyGroup> StudyGroups => Set<StudyGroup>();

    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<SharedDeck> SharedDecks => Set<SharedDeck>();

    /// <summary>Audit log.</summary>
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        TimeSlot.Register(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StudyForgeDbContext).Assembly);
    }
}
