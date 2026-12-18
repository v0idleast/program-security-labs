namespace StudyForge.Domain.Auditing;

/// <summary>Significant actions kept in the audit log.</summary>
public enum AuditAction
{
    /// <summary>An account was created.</summary>
    Register,

    /// <summary>Somebody signed in, or tried to.</summary>
    SignIn,

    /// <summary>Card generation was started.</summary>
    GenerateCards,

    /// <summary>A deck was deleted.</summary>
    DeleteDeck,

    /// <summary>Uploaded material was deleted.</summary>
    DeleteDocument,

    /// <summary>A study group was deleted.</summary>
    DeleteGroup,

    /// <summary>An administrator blocked an account.</summary>
    BlockUser,

    /// <summary>An administrator unblocked an account.</summary>
    UnblockUser,

    /// <summary>An administrator changed the daily AI limit of an account.</summary>
    ChangeAiLimit,
}
