using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Tests.Quizzes;

public sealed class AnswerCheckerTests
{
    [Theory]
    [InlineData("1945", "1945")]
    [InlineData(" 3,14 ", "3.14")]
    [InlineData("F=MA", "F = ma")]
    [InlineData("h2o", "H₂O")]
    [InlineData("1991.", "1991")]
    [InlineData("−5", "-5")]
    public void Exact_IgnoresOnlyFormatting(string given, string expected) =>
        new ExactAnswerChecker().IsCorrect(given, expected).Should().BeTrue();

    [Theory]
    [InlineData("1946", "1945")]
    [InlineData("5", "-5")]
    [InlineData("C#", "C++")]
    [InlineData("314", "3.14")]
    [InlineData("", "1945")]
    [InlineData(".", ".")]
    public void Exact_RejectsAnythingElse(string given, string expected) =>
        new ExactAnswerChecker().IsCorrect(given, expected).Should().BeFalse();

    [Theory]
    [InlineData("Mitochondrion", "mitochondrion")]
    [InlineData("mitochondrian", "Mitochondrion")] // 1 of 13 letters
    [InlineData("basic unit of life!", "The basic unit of life")]
    [InlineData("well known", "well-known")]
    [InlineData("п’ять", "п'ять")]
    [InlineData("фотосинтез", "Фотосинтез.")]
    [InlineData("фотосинез", "фотосинтез")] // 1 of 10
    [InlineData("It started in 1939 in Europe", "It started in 1939, in Europe")]
    public void Fuzzy_AcceptsSmallMistakes(string given, string expected) =>
        new FuzzyAnswerChecker().IsCorrect(given, expected).Should().BeTrue();

    [Theory]
    [InlineData("", "cell")]
    [InlineData("   ", "cell")]
    [InlineData("?!", "cell")]
    [InlineData("meiosis", "mitosis")]
    [InlineData("hydrophobic", "hydrophilic")]
    [InlineData("гідрофобний", "гідрофільний")]
    [InlineData("decrease", "increase")]
    [InlineData("The second world war started in 1938", "The second world war started in 1939")]
    [InlineData("The membrane is not permeable to large ions", "The membrane is permeable to large ions")]
    [InlineData("Мембрана не проникна для великих іонів", "Мембрана проникна для великих іонів")]
    public void Fuzzy_RejectsOtherAnswers(string given, string expected) =>
        new FuzzyAnswerChecker().IsCorrect(given, expected).Should().BeFalse();

    [Theory]
    [InlineData(3, true)] // 3 of 20 letters differ: exactly 85 %
    [InlineData(4, false)] // 80 %
    public void Fuzzy_ThresholdIsInclusive(int mistakes, bool accepted)
    {
        var expected = new string('a', 20);
        var given = new string('x', mistakes) + new string('a', 20 - mistakes);

        new FuzzyAnswerChecker().IsCorrect(given, expected).Should().Be(accepted);
    }

    [Theory]
    [InlineData("", "", 0)]
    [InlineData("", "abc", 3)]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("кіт", "кит", 1)]
    public void Distance_IsLevenshtein(string a, string b, int distance)
    {
        FuzzyAnswerChecker.Distance(a, b).Should().Be(distance);
        FuzzyAnswerChecker.Distance(b, a).Should().Be(distance);
    }

    [Theory]
    [InlineData("2", "2", true)]
    [InlineData("1", "2", false)]
    [InlineData("", "2", false)]
    [InlineData("-2", "2", false)]
    [InlineData("two", "2", false)]
    public void Choice_ComparesOptionNumbers(string given, string expected, bool correct) =>
        new ChoiceAnswerChecker().IsCorrect(given, expected).Should().Be(correct);

    [Theory]
    [InlineData("1945", typeof(ExactAnswerChecker))]
    [InlineData("C++", typeof(ExactAnswerChecker))]
    [InlineData("F = m * a", typeof(ExactAnswerChecker))]
    [InlineData("CO₂", typeof(ExactAnswerChecker))]
    [InlineData("Mitochondrion", typeof(FuzzyAnswerChecker))]
    [InlineData("well-known, (really)", typeof(FuzzyAnswerChecker))]
    [InlineData("The second world war started in 1939", typeof(FuzzyAnswerChecker))]
    public void CheckerFor_PicksByExpectedAnswer(string expected, Type checker) =>
        AnswerText.CheckerFor(expected).Should().BeOfType(checker);
}
