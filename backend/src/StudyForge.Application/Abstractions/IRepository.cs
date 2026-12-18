using StudyForge.Domain.Common;

namespace StudyForge.Application.Abstractions;

/// <summary>Generic persistence port for an aggregate. Changes are written by <see cref="SaveChangesAsync"/>.</summary>
/// <typeparam name="T">Entity type.</typeparam>
public interface IRepository<T>
    where T : Entity
{
    /// <summary>Stages a new entity for insertion.</summary>
    void Add(T entity);

    /// <summary>Stages an entity for deletion.</summary>
    void Remove(T entity);

    /// <summary>Finds an entity by id, or returns <c>null</c>. Does not check ownership.</summary>
    Task<T?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Persists all staged changes in one transaction.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
