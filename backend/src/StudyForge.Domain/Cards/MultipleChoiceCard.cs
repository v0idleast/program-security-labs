using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Cards;

/// <summary>A question with 2–6 distinct options, exactly one of which is correct.</summary>
public sealed class MultipleChoiceCard : Card
{
    /// <summary>Maximum length of <see cref="Question"/>.</summary>
    public const int QuestionMaxLength = 1000;

    /// <summary>Maximum length of one option.</summary>
    public const int OptionMaxLength = 300;

    /// <summary>Minimum number of options.</summary>
    public const int MinOptions = 2;

    /// <summary>Maximum number of options.</summary>
    public const int MaxOptions = 6;

    private List<string> _options = [];

    private MultipleChoiceCard()
    {
        Question = string.Empty;
    }

    private MultipleChoiceCard(
        Guid deckId, CardOrigin origin, string question, IEnumerable<string> options, int correctIndex, string? explanation, DateTimeOffset now)
        : base(deckId, origin, explanation, now)
    {
        Question = Guard.RequiredText(question, "question", QuestionMaxLength);
        _options = ValidOptions(options);
        CorrectIndex = ValidCorrectIndex(correctIndex, _options.Count);
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.MultipleChoice;

    /// <summary>What the student is asked.</summary>
    public string Question { get; private set; }

    /// <summary>Answer options in display order.</summary>
    public IReadOnlyList<string> Options => _options;

    /// <summary>Zero-based index of the correct option.</summary>
    public int CorrectIndex { get; private set; }

    /// <summary>Text of the correct option.</summary>
    public string CorrectOption => _options[CorrectIndex];

    /// <inheritdoc />
    public override string Front => Question;

    /// <inheritdoc />
    public override string Back => CorrectOption;

    /// <inheritdoc />
    public override QuizQuestion CreateQuizQuestion(Random random) =>
        new ChoiceQuestion(Id, Question, Options, CorrectIndex, Explanation, random);

    /// <summary>Creates a multiple-choice card.</summary>
    /// <exception cref="DomainValidationException">Question, options or correct index break a rule.</exception>
    public static MultipleChoiceCard Create(
        Guid deckId, CardOrigin origin, string question, IEnumerable<string> options, int correctIndex, string? explanation, DateTimeOffset now) =>
        new(deckId, origin, question, options, correctIndex, explanation, now);

    /// <summary>Replaces the content; the lifecycle state is kept.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is rejected.</exception>
    /// <exception cref="DomainValidationException">Question, options or correct index break a rule.</exception>
    public void Edit(string question, IEnumerable<string> options, int correctIndex, string? explanation, DateTimeOffset now)
    {
        EnsureEditable(nameof(Edit));
        var newQuestion = Guard.RequiredText(question, "question", QuestionMaxLength);
        var newOptions = ValidOptions(options);
        var newCorrectIndex = ValidCorrectIndex(correctIndex, newOptions.Count);
        SetExplanation(explanation);
        Question = newQuestion;
        _options = newOptions;
        CorrectIndex = newCorrectIndex;
        MarkEdited(now);
    }

    /// <inheritdoc />
    protected override Card CopyContent(Guid deckId, DateTimeOffset now) => Create(deckId, Origin, Question, Options, CorrectIndex, Explanation, now);

    private static List<string> ValidOptions(IEnumerable<string> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var result = options.Select(o => Guard.RequiredText(o, "options", OptionMaxLength)).ToList();
        if (result.Count is < MinOptions or > MaxOptions)
        {
            throw new DomainValidationException("options", $"Give between {MinOptions} and {MaxOptions} options.");
        }

        if (result.Distinct(StringComparer.OrdinalIgnoreCase).Count() != result.Count)
        {
            throw new DomainValidationException("options", "Options must be different from each other.");
        }

        return result;
    }

    private static int ValidCorrectIndex(int correctIndex, int optionCount) =>
        correctIndex >= 0 && correctIndex < optionCount
            ? correctIndex
            : throw new DomainValidationException("correctIndex", "Choose which option is correct.");
}
