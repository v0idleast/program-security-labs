using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Abstractions;
using StudyForge.Domain.Common;

namespace StudyForge.Infrastructure.Persistence.Repositories;

/// <summary>EF Core implementation of the generic repository; specific repositories add their queries.</summary>
internal abstract class EfRepository<T>(StudyForgeDbContext db) : IRepository<T>
    where T : Entity
{
    protected StudyForgeDbContext Db => db;

    protected DbSet<T> Set => db.Set<T>();

    public void Add(T entity) => Set.Add(entity);

    public void Remove(T entity) => Set.Remove(entity);

    public async Task<T?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await Set.FindAsync([id], cancellationToken);

    public virtual Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
