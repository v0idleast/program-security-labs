namespace StudyForge.Domain.Generation;

/// <summary>State of a <see cref="GenerationJob"/>.</summary>
public enum GenerationJobStatus
{
    /// <summary>Waiting for the background worker.</summary>
    Queued,

    /// <summary>The worker is generating cards.</summary>
    Running,

    /// <summary>Finished; every card came from the generator the student chose.</summary>
    Succeeded,

    /// <summary>Finished, but the AI could not be used for some or all of the text; the reason is stored.</summary>
    FallbackUsed,

    /// <summary>Finished without any usable card, or interrupted too often.</summary>
    Failed,

    /// <summary>Stopped by the student; drafts saved so far are kept.</summary>
    Cancelled,
}
