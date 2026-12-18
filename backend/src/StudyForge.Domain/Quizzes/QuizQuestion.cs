using StudyForge.Domain.Cards;
using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Quizzes;

/// <summary>
/// One question of a quiz with the student's answer. It is a <b>copy</b> of the card's content made when the quiz was
/// built, so editing the card later never changes a running quiz or an old result. Deleting the card erases the copy once the quiz is
/// finished (<see cref="Erase"/>): the verdict stays, the text goes.
/// </summary>
public abstract class QuizQuestion : Entity
{
    /// <summary>Maximum length of one typed value.</summary>
    public const int AnswerMaxLength = 2000;

    private List<string> _given = [];

    /// <summary>Used by EF Core when materialising a subclass.</summary>
    protected QuizQuestion()
    {
        Prompt = string.Empty;
    }

    /// <summary>Copies the parts every kind has.</summary>
    protected QuizQuestion(Guid cardId, string prompt, string? explanation)
    {
        CardId = cardId;
        Prompt = prompt;
        Explanation = explanation;
    }

    /// <summary>Quiz the question belongs to.</summary>
    public Guid QuizId { get; private set; }

    /// <summary>Card the question was made from; <c>null</c> once that card is deleted.</summary>
    public Guid? CardId { get; private set; }

    /// <summary>Position in the quiz, from 1.</summary>
    public int Order { get; private set; }

    /// <summary>Kind of the source card.</summary>
    public abstract CardKind Kind { get; }

    /// <summary>What the student is asked; never contains the answer.</summary>
    public string Prompt { get; private set; }

    /// <summary>Shown with the result.</summary>
    public string? Explanation { get; private set; }

    /// <summary>Answer options in display order; empty for questions answered by typing.</summary>
    public virtual IReadOnlyList<string> Options => [];

    /// <summary>One entry per text box, holding its optional hint; empty for multiple choice.</summary>
    public virtual IReadOnlyList<string?> Hints => [];

    /// <summary>The right answer as text, one entry per expected value. Must not reach the student before grading.</summary>
    public abstract IReadOnlyList<string> CorrectAnswers { get; }

    /// <summary>What the student answered; empty when nothing was entered.</summary>
    public IReadOnlyList<string> GivenAnswers => _given;

    /// <summary>Verdict; <c>null</c> until the quiz is graded.</summary>
    public bool? IsCorrect { get; private set; }

    /// <summary>Whether the texts are gone because the card was deleted. A question always has a prompt otherwise.</summary>
    public bool IsErased => Prompt.Length == 0;

    /// <summary>How many values a complete answer has.</summary>
    protected abstract int ValueCount { get; }

    /// <summary>Adds the question to a quiz at a position.</summary>
    internal void PlaceIn(Guid quizId, int order)
    {
        QuizId = quizId;
        Order = order;
    }

    /// <summary>Stores the answer, replacing an earlier one; an empty list clears it.</summary>
    /// <exception cref="DomainValidationException">Wrong number of values, or a value that is too long or not an option.</exception>
    internal void Answer(IReadOnlyList<string> values)
    {
        var clean = values.Select(v => v?.Trim() ?? string.Empty).ToList();
        if (clean.Count != 0 && clean.Count != ValueCount)
        {
            throw new DomainValidationException("values", $"This question needs {ValueCount} value(s).");
        }

        if (clean.Exists(v => v.Length > AnswerMaxLength))
        {
            throw new DomainValidationException("values", $"Use at most {AnswerMaxLength} characters.");
        }

        clean.ForEach(ValidateValue);
        _given = clean.TrueForAll(v => v.Length == 0) ? [] : clean;
    }

    /// <summary>Decides whether the answer is right. A question without an answer is wrong.</summary>
    internal bool Grade()
    {
        var correct = _given.Count == ValueCount && Check(_given);
        IsCorrect = correct;
        return correct;
    }

    /// <summary>Removes everything that came from the card or was typed by the student; order, kind and verdict stay.</summary>
    internal void Erase()
    {
        Prompt = string.Empty;
        Explanation = null;
        _given = [];
        EraseAnswer();
    }

    /// <summary>Removes the kind-specific copy of the answer.</summary>
    protected abstract void EraseAnswer();

    /// <summary>Kind-specific check of one value.</summary>
    protected virtual void ValidateValue(string value)
    {
    }

    /// <summary>Kind-specific comparison; <paramref name="given"/> has <see cref="ValueCount"/> entries.</summary>
    protected abstract bool Check(IReadOnlyList<string> given);
}
