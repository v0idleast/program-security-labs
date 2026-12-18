using System.Text;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Users;

namespace StudyForge.Domain.Tests.Users;

public sealed class TwoFactorTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Values of RFC 6238, appendix B (SHA-1), last six of the eight digits.</summary>
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void Codes_AreThoseOfTheStandard(long seconds, string code) =>
        Totp.CodeFor(RfcSecret, Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(seconds))).Should().Be(code);

    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Base32_IsThatOfTheStandard(string text, string expected) => Totp.ToBase32(Encoding.ASCII.GetBytes(text)).Should().Be(expected);

    [Fact]
    public void ACode_IsAcceptedOneStepAround_AndNotLonger()
    {
        var secret = Totp.GenerateSecret();
        var step = Totp.StepAt(Now);

        Totp.FindStep(secret, Totp.CodeFor(secret, step), Now).Should().Be(step);
        Totp.FindStep(secret, Totp.CodeFor(secret, step - 1), Now).Should().Be(step - 1);
        Totp.FindStep(secret, Totp.CodeFor(secret, step + 1), Now).Should().Be(step + 1);
        Totp.FindStep(RfcSecret, Totp.CodeFor(RfcSecret, 1), DateTimeOffset.FromUnixTimeSeconds(59 + 60)).Should().BeNull();
        Totp.FindStep(secret, "", Now).Should().BeNull();
    }

    [Fact]
    public void Secrets_AreRandom() => Totp.GenerateSecret().Should().HaveCount(20).And.NotEqual(Totp.GenerateSecret());

    [Fact]
    public void RecoveryCodes_AreDifferent_AndTheirHashIgnoresHowTheyAreTyped()
    {
        var codes = RecoveryCode.GenerateSet();

        codes.Should().HaveCount(10).And.OnlyHaveUniqueItems().And.OnlyContain(c => System.Text.RegularExpressions.Regex.IsMatch(c, "^[A-HJKMNP-Z2-9]{5}-[A-HJKMNP-Z2-9]{5}$"));
        RecoveryCode.Hash(codes[0].ToLowerInvariant().Replace("-", " ")).Should().Be(RecoveryCode.Hash(codes[0])).And.NotBe(RecoveryCode.Hash(codes[1]));
    }

    [Fact]
    public void AStepAndEarlierOnes_CannotBeUsedAgain()
    {
        var twoFactor = Enabled(100);

        twoFactor.TryUseStep(100).Should().BeFalse("it confirmed the set-up");
        twoFactor.TryUseStep(102).Should().BeTrue();
        twoFactor.TryUseStep(102).Should().BeFalse();
        twoFactor.TryUseStep(101).Should().BeFalse();
    }

    [Fact]
    public void ARecoveryCode_IsUsedUp_AndReplacedOnesStopWorking()
    {
        var twoFactor = Enabled(1, "a", "b");

        twoFactor.TryUseRecoveryCode("a").Should().BeTrue();
        twoFactor.TryUseRecoveryCode("a").Should().BeFalse();
        twoFactor.ReplaceRecoveryCodes(["c"]);
        twoFactor.TryUseRecoveryCode("b").Should().BeFalse();
        twoFactor.TryUseRecoveryCode("c").Should().BeTrue();
    }

    [Fact]
    public void WhilePending_NothingIsAccepted_AndOnceEnabledTheSecretStays()
    {
        var pending = TwoFactorAuth.Start(Guid.NewGuid(), "x");
        pending.Restart("y");
        pending.IsEnabled.Should().BeFalse();
        pending.TryUseStep(5).Should().BeFalse();
        pending.TryUseRecoveryCode("a").Should().BeFalse();
        FluentActions.Invoking(() => pending.ReplaceRecoveryCodes(["a"])).Should().Throw<InvalidStateTransitionException>();

        var enabled = Enabled(1);
        FluentActions.Invoking(() => enabled.Restart("z")).Should().Throw<InvalidStateTransitionException>();
        FluentActions.Invoking(() => enabled.Enable(2, [], Now)).Should().Throw<InvalidStateTransitionException>();
        FluentActions.Invoking(() => TwoFactorAuth.Start(Guid.Empty, "x")).Should().Throw<ArgumentException>();
    }

    private static TwoFactorAuth Enabled(long step, params string[] hashes)
    {
        var twoFactor = TwoFactorAuth.Start(Guid.NewGuid(), "x");
        twoFactor.Enable(step, hashes, Now);
        return twoFactor;
    }
}
