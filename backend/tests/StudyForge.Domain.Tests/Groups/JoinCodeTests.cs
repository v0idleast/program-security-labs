using StudyForge.Domain.Groups;

namespace StudyForge.Domain.Tests.Groups;

public sealed class JoinCodeTests
{
    [Fact]
    public void Generate_GivesDifferentReadableCodes()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => JoinCode.Generate()).ToList();

        codes.Should().OnlyHaveUniqueItems();
        codes.Should().OnlyContain(c => c.Length == 8 && JoinCode.Parse(c) == c);
        string.Concat(codes).Should().NotContainAny("0", "O", "1", "I", "L");
    }

    [Theory]
    [InlineData("ABCD2345")]
    [InlineData("abcd2345")]
    [InlineData(" abcd-2345 ")]
    [InlineData("AB CD 23 45")]
    public void Parse_AcceptsCodesAsPeopleTypeThem(string input) => JoinCode.Parse(input).Should().Be("ABCD2345");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCD234")]
    [InlineData("ABCD23456")]
    [InlineData("ABCD234O")]
    [InlineData("ABCD234'")]
    [InlineData("АBCD2345")] // Cyrillic А
    public void Parse_RejectsEverythingElse(string? input) => JoinCode.Parse(input).Should().BeNull();
}
