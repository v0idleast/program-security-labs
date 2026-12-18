namespace StudyForge.Application.Generation;

/// <summary>Why a generator could not deliver.</summary>
public enum GenerationFailure
{
    /// <summary>The model service is not running or answers with an error.</summary>
    Unavailable,

    /// <summary>The model is not installed, or not a local one.</summary>
    ModelMissing,

    /// <summary>The provider is switched off or not configured.</summary>
    Disabled,

    /// <summary>No answer within the time limit.</summary>
    Timeout,

    /// <summary>The answer contains no usable card.</summary>
    InvalidResponse,

    /// <summary>The passage does not fit the model's context window.</summary>
    PromptTooLong,

    /// <summary>The model declined to work with the passage.</summary>
    Refused,
}
