namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Thrown when an entity's state machine is asked to perform a transition that is not allowed
/// from its current state (for example accepting a card that was already rejected).
/// </summary>
public sealed class InvalidStateTransitionException : DomainException
{
    /// <summary>Creates the exception for a forbidden transition.</summary>
    /// <param name="entityName">Name of the entity, e.g. <c>Card</c>.</param>
    /// <param name="fromState">State the entity is currently in.</param>
    /// <param name="action">Transition (method) that was attempted.</param>
    public InvalidStateTransitionException(string entityName, string fromState, string action)
        : base($"{entityName} in state '{fromState}' cannot perform '{action}'.")
    {
        EntityName = entityName;
        FromState = fromState;
        Action = action;
    }

    /// <summary>Name of the entity whose transition failed.</summary>
    public string EntityName { get; }

    /// <summary>State the entity was in when the transition was attempted.</summary>
    public string FromState { get; }

    /// <summary>The attempted transition.</summary>
    public string Action { get; }
}
