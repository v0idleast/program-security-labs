namespace StudyForge.Domain.Auditing;

/// <summary>Kind of object an audited action was about.</summary>
public enum AuditTarget
{
    /// <summary>A user account.</summary>
    User,

    /// <summary>A deck.</summary>
    Deck,

    /// <summary>Uploaded material.</summary>
    Document,

    /// <summary>A study group.</summary>
    Group,

    /// <summary>A card-generation job.</summary>
    GenerationJob,
}
