namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Thrown when a requested entity does not exist or is not visible to the current user.
/// The API maps it to HTTP 404.
/// </summary>
public sealed class EntityNotFoundException : DomainException
{
    /// <summary>Creates the exception for a missing entity.</summary>
    /// <param name="entityName">Name of the entity, e.g. <c>Deck</c>.</param>
    /// <param name="id">Identifier that was looked up.</param>
    public EntityNotFoundException(string entityName, object id)
        : base($"{entityName} '{id}' was not found.")
    {
        EntityName = entityName;
        Id = id;
    }

    /// <summary>Name of the missing entity.</summary>
    public string EntityName { get; }

    /// <summary>Identifier that was looked up.</summary>
    public object Id { get; }
}
