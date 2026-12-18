using StudyForge.Domain.Auditing;

namespace StudyForge.Domain.Tests.Auditing;

public sealed class AuditEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static AuditEntry Entry(string? details, Guid? target = null) =>
        AuditEntry.Create(null, AuditAction.BlockUser, AuditOutcome.Success, AuditTarget.User, target ?? Guid.NewGuid(), details, Now);

    [Fact]
    public void Create_KeepsWhoDidWhatWhenAndWithWhatResult()
    {
        var (actor, target) = (Guid.NewGuid(), Guid.NewGuid());

        var entry = AuditEntry.Create(actor, AuditAction.ChangeAiLimit, AuditOutcome.Denied, AuditTarget.User, target, " 5 → 10 ", Now);

        entry.Should().BeEquivalentTo(new
        {
            ActorId = actor, Action = AuditAction.ChangeAiLimit, Outcome = AuditOutcome.Denied, TargetType = AuditTarget.User, TargetId = target, Details = "5 → 10", Timestamp = Now,
        });
    }

    [Fact]
    public void Details_AreOptionalAndLimited()
    {
        Entry(null).Details.Should().BeNull();
        Entry("  ").Details.Should().BeNull();
        Entry(new string('x', 300)).Details.Should().HaveLength(300).And.NotEndWith("…");
        Entry(new string('x', 301)).Details.Should().HaveLength(300).And.EndWith("…");
    }

    [Fact]
    public void ATarget_IsRequired() => FluentActions.Invoking(() => Entry(null, Guid.Empty)).Should().Throw<ArgumentException>();

    [Fact]
    public void AnEntry_CannotBeChanged() =>
        typeof(AuditEntry).GetProperties().Where(p => p.Name != "Id").Should().OnlyContain(p => p.SetMethod!.IsPrivate);
}
