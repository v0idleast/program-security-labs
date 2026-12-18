using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Reviews;

namespace StudyForge.Domain.Tests.Reviews;

public sealed class ReviewGradeTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    public void From_AcceptsZeroToFive_AndBelowThreeIsALapse(int value, bool lapse)
    {
        var grade = ReviewGrade.From(value);

        grade.Value.Should().Be(value);
        grade.IsLapse.Should().Be(lapse);
        grade.ToString().Should().Be(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public void From_RejectsOutOfRange(int value)
    {
        FluentActions.Invoking(() => ReviewGrade.From(value))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("grade");
    }

    [Fact]
    public void Buttons_MapTo_1_3_4_5()
    {
        new[] { ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy }
            .Select(g => g.Value).Should().Equal(1, 3, 4, 5);
    }
}
