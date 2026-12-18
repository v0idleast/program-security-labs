using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Reviews;

/// <summary>
/// How well the student recalled a card, on the SM-2 scale 0–5:
/// 0 = complete blackout … 3 = correct with serious difficulty … 5 = perfect, instant recall.
/// Grades below 3 are a <em>lapse</em> (the card was forgotten).
/// </summary>
/// <remarks>
/// The review screen offers four buttons mapped to SM-2 grades:
/// Again = 1, Hard = 3, Good = 4, Easy = 5 (see <see cref="Again"/> … <see cref="Easy"/>).
/// </remarks>
public readonly record struct ReviewGrade
{
    /// <summary>Lowest grade.</summary>
    public const int Min = 0;

    /// <summary>Highest grade.</summary>
    public const int Max = 5;

    /// <summary>Lowest grade that counts as remembered.</summary>
    public const int PassThreshold = 3;

    private ReviewGrade(int value) => Value = value;

    /// <summary>"Again" button: forgotten.</summary>
    public static ReviewGrade Again { get; } = new(1);

    /// <summary>"Hard" button: recalled with serious difficulty.</summary>
    public static ReviewGrade Hard { get; } = new(3);

    /// <summary>"Good" button: recalled after some hesitation.</summary>
    public static ReviewGrade Good { get; } = new(4);

    /// <summary>"Easy" button: perfect recall.</summary>
    public static ReviewGrade Easy { get; } = new(5);

    /// <summary>The grade 0–5.</summary>
    public int Value { get; }

    /// <summary>Whether the card was forgotten (grade below <see cref="PassThreshold"/>).</summary>
    public bool IsLapse => Value < PassThreshold;

    /// <summary>Creates a grade from its number.</summary>
    /// <exception cref="DomainValidationException">The value is outside 0–5.</exception>
    public static ReviewGrade From(int value) =>
        value is >= Min and <= Max
            ? new ReviewGrade(value)
            : throw new DomainValidationException("grade", $"The grade must be between {Min} and {Max}.");

    /// <inheritdoc />
    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
