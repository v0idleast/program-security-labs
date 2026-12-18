namespace StudyForge.Application.Generation;

/// <summary>Thrown by a generator that cannot deliver; the message is shown to the student.</summary>
public sealed class CardGenerationException : Exception
{
    /// <summary>Creates the exception.</summary>
    public CardGenerationException(GenerationFailure failure, string message, Exception? inner = null)
        : base(message, inner)
    {
        Failure = failure;
    }

    /// <summary>What went wrong.</summary>
    public GenerationFailure Failure { get; }

    /// <summary>Whether further requests of the same job would fail the same way.</summary>
    public bool AffectsWholeJob => Failure is not (GenerationFailure.InvalidResponse or GenerationFailure.PromptTooLong or GenerationFailure.Refused);

    /// <summary>Whether a second try can help.</summary>
    public bool IsWorthRetrying => Failure is GenerationFailure.InvalidResponse or GenerationFailure.Timeout;

    /// <summary>Tokens spent before failing, for the statistics.</summary>
    public (int Input, int Output) Tokens { get; init; }
}
