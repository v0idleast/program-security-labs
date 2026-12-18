using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Users;

namespace StudyForge.Domain.Tests.Users;

public sealed class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Issue_CreatesActiveTokenThatExpiresAfterLifetime()
    {
        var token = RefreshToken.Issue(UserId, "hash", Now, TimeSpan.FromDays(7));

        token.Id.Should().NotBeEmpty();
        token.UserId.Should().Be(UserId);
        token.CreatedAt.Should().Be(Now);
        token.ExpiresAt.Should().Be(Now.AddDays(7));
        token.IsRevoked.Should().BeFalse();
        token.IsActive(Now).Should().BeTrue();
    }

    [Fact]
    public void IsActive_IsFalseFromTheExpiryMomentOn()
    {
        var token = RefreshToken.Issue(UserId, "hash", Now, TimeSpan.FromDays(1));

        token.IsActive(Now.AddDays(1).AddTicks(-1)).Should().BeTrue();
        token.IsActive(Now.AddDays(1)).Should().BeFalse();
    }

    [Fact]
    public void Revoke_DeactivatesTokenAndRecordsReplacement()
    {
        var token = RefreshToken.Issue(UserId, "hash", Now, TimeSpan.FromDays(7));
        var replacement = Guid.NewGuid();

        token.Revoke(Now.AddHours(1), replacement);

        token.IsRevoked.Should().BeTrue();
        token.RevokedAt.Should().Be(Now.AddHours(1));
        token.ReplacedByTokenId.Should().Be(replacement);
        token.IsActive(Now.AddHours(2)).Should().BeFalse();
    }

    [Fact]
    public void Revoke_Twice_ThrowsInvalidStateTransition()
    {
        var token = RefreshToken.Issue(UserId, "hash", Now, TimeSpan.FromDays(7));
        token.Revoke(Now);

        var act = () => token.Revoke(Now);

        act.Should().Throw<InvalidStateTransitionException>().Which.FromState.Should().Be("Revoked");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Issue_RejectsEmptyHash(string hash)
    {
        var act = () => RefreshToken.Issue(UserId, hash, Now, TimeSpan.FromDays(1));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Issue_RejectsEmptyUserAndNonPositiveLifetime()
    {
        FluentActions.Invoking(() => RefreshToken.Issue(Guid.Empty, "hash", Now, TimeSpan.FromDays(1)))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => RefreshToken.Issue(UserId, "hash", Now, TimeSpan.Zero))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UserRoles_ListsStudentAndAdmin()
    {
        UserRoles.All.Should().Equal(UserRoles.Student, UserRoles.Admin);
    }
}
