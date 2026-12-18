using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Admin;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Security;

public sealed class RefusedAndOldAuditEntriesTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    [Fact]
    public async Task AStudentTryingAdministrativeChanges_IsRecorded_ButCannotFillTheLog()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var victim = await StudentClient.RegisterAsync(factory);

        for (var i = 0; i < 5; i++)
        {
            (await student.BlockAsync(i == 0 ? victim.UserId : Guid.NewGuid()).StatusAsync()).Should().Be(HttpStatusCode.Forbidden);
        }

        await student.UnblockAsync(victim.UserId);
        await student.SetQuotaAsync(victim.UserId, 1000);
        (await student.Http.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var admin = await StudentClient.AdminAsync(factory);
        var entries = (await admin.AuditAsync($"userId={student.UserId}&outcome=Denied")).Items;
        entries.Select(e => e.Action).Should().BeEquivalentTo([AuditAction.BlockUser, AuditAction.UnblockUser, AuditAction.ChangeAiLimit]);
        entries.Should().OnlyContain(e => e.TargetId == victim.UserId);
        (await admin.UserAsync(victim.UserId)).IsBlocked.Should().BeFalse();
    }

    [Fact]
    public async Task ALockedAccount_IsRecordedOnceAMinute_WrongPasswordsAlways()
    {
        var student = await StudentClient.RegisterAsync(factory);
        for (var i = 0; i < 12; i++)
        {
            await factory.CreateClient().LoginAsync(student.Email, "wrong-pass-1");
        }

        var admin = await StudentClient.AdminAsync(factory);
        var entries = (await admin.AuditAsync($"userId={student.UserId}&outcome=Denied")).Items;
        entries.Count(e => e.Details == "Wrong password.").Should().Be(4);
        entries.Count(e => e.Details == "Too many failed attempts.").Should().Be(1);
    }

    [Fact]
    public async Task Cleanup_DeletesOnlyOldEntriesAndLongExpiredSessions()
    {
        var clock = new MutableClock();
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IClock>(clock)));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        var student = await StudentClient.RegisterAsync(factory);
        var now = clock.UtcNow;
        var (old, kept) = (Entry(now.AddDays(-366)), Entry(now.AddDays(-364)));
        var (longExpired, justExpired) = (Token("a", now.AddDays(-50)), Token("b", now.AddDays(-10)));
        db.AddRange(old, kept, longExpired, justExpired);
        await db.SaveChangesAsync();

        await scope.ServiceProvider.GetRequiredService<DatabaseCleanup>().RunAsync(default);

        (await db.AuditEntries.AsNoTracking().Where(e => e.Id == old.Id || e.Id == kept.Id).Select(e => e.Id).ToListAsync()).Should().Equal(kept.Id);
        (await db.RefreshTokens.AsNoTracking().Where(t => t.UserId == student.UserId).Select(t => t.Id).ToListAsync())
            .Should().HaveCount(2, "the current session and the recently expired one").And.NotContain(longExpired.Id);

        AuditEntry Entry(DateTimeOffset at) => AuditEntry.Create(null, AuditAction.SignIn, AuditOutcome.Success, AuditTarget.User, student.UserId, null, at);
        RefreshToken Token(string hash, DateTimeOffset at) => RefreshToken.Issue(student.UserId, hash + Guid.NewGuid().ToString("N"), at, TimeSpan.FromDays(7));
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void Retention_CannotBeSetSoShortThatTheLogIsUseless(int days, bool valid) =>
        new AuditSettings { RetentionDays = days }.IsValid().Should().Be(valid);
}
