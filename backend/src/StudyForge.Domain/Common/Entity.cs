namespace StudyForge.Domain.Common;

/// <summary>
/// Base type of every domain entity: an object with a stable identity. Two entities are equal when
/// they have the same type and the same <see cref="Id"/>, whatever their other values are.
/// </summary>
public abstract class Entity : IEquatable<Entity>
{
    /// <summary>Creates an entity with a new random identity.</summary>
    protected Entity()
    {
        Id = Guid.NewGuid();
    }

    /// <summary>Primary key, assigned when the entity is created (never by the database).</summary>
    public Guid Id { get; protected set; }

    /// <inheritdoc />
    public bool Equals(Entity? other) =>
        other is not null && other.GetType() == GetType() && other.Id == Id;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as Entity);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
