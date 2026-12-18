namespace StudyForge.Domain.Common;

/// <summary>An entity that remembers when it was created and last changed (both UTC).</summary>
public abstract class AuditableEntity : Entity
{
    /// <summary>When the entity was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the entity was last changed; equals <see cref="CreatedAt"/> until the first change.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Sets both timestamps; called once by the creating factory method.</summary>
    protected void MarkCreated(DateTimeOffset now)
    {
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Records that the entity was changed at <paramref name="now"/>.</summary>
    protected void Touch(DateTimeOffset now) => UpdatedAt = now;
}
