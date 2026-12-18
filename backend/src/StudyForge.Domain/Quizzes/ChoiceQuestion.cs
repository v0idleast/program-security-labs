using System.Globalization;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Quizzes;

/// <summary>A multiple-choice card as a question, with its options shuffled once when the quiz is built.</summary>
public sealed class ChoiceQuestion : QuizQuestion
{
    // Options that refer to the other ones only make sense at the end of the list.
    private static readonly string[] LastOptionMarkers =
        ["of the above", "of these", "вищезазначен", "вищенаведен", "вищеперелічен", "з переліченого", "з наведеного"];

    private static readonly ChoiceAnswerChecker Checker = new();

    private List<string> _options = [];

    private ChoiceQuestion()
    {
    }

    /// <summary>Copies a multiple-choice card and shuffles its options.</summary>
    public ChoiceQuestion(Guid cardId, string prompt, IReadOnlyList<string> options, int correctIndex, string? explanation, Random random)
        : base(cardId, prompt, explanation)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(random);
        var order = Enumerable.Range(0, options.Count).ToArray();
        random.Shuffle(order);
        order = [.. order.OrderBy(i => IsLastOption(options[i]))]; // stable sort, the rest stays shuffled

        _options = [.. order.Select(i => options[i])];
        CorrectIndex = Array.IndexOf(order, correctIndex);
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.MultipleChoice;

    /// <inheritdoc />
    public override IReadOnlyList<string> Options => _options;

    /// <summary>Position of the right option in <see cref="Options"/>.</summary>
    public int CorrectIndex { get; private set; }

    /// <inheritdoc />
    public override IReadOnlyList<string> CorrectAnswers => IsErased ? [] : [_options[CorrectIndex]];

    /// <inheritdoc />
    protected override int ValueCount => 1;

    /// <inheritdoc />
    protected override void EraseAnswer()
    {
        _options = [];
        CorrectIndex = 0;
    }

    /// <inheritdoc />
    protected override void ValidateValue(string value)
    {
        if (value.Length > 0 && !(ChoiceAnswerChecker.TryParse(value, out var index) && index < _options.Count))
        {
            throw new DomainValidationException("values", "Choose one of the options.");
        }
    }

    /// <inheritdoc />
    protected override bool Check(IReadOnlyList<string> given) =>
        Checker.IsCorrect(given[0], CorrectIndex.ToString(CultureInfo.InvariantCulture));

    private static bool IsLastOption(string option) =>
        LastOptionMarkers.Any(marker => option.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
