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

    /// <summary>A password was changed.</summary>
    ChangePassword,

    /// <summary>Two-factor sign-in was turned on.</summary>
    EnableTwoFactor,

    /// <summary>Two-factor sign-in was turned off by its owner.</summary>
    DisableTwoFactor,

    /// <summary>The recovery codes were replaced.</summary>
    RenewRecoveryCodes,

    /// <summary>An administrator removed the second factor of an account whose owner lost it.</summary>
    ResetTwoFactor,
}
