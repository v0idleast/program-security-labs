using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Tests.Documents;

public sealed class TokenEstimatorTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("abcd", 1)]
    [InlineData("abcde", 2)]
    [InlineData("Привіт", 3)] // 6 Cyrillic letters / 2.5
    [InlineData("Cell клітина", 5)] // 5 ASCII / 4 + 7 Cyrillic / 2.5 = 1.25 + 2.8
    public void EstimatesTokensByScript(string text, int expected) => TokenEstimator.Estimate(text).Should().Be(expected);
}
