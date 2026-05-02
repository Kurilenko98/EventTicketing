using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EventTicketing.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    [Obsolete("Use transaction behavior instead. Will be removed in Stage 8.")]
    DatabaseFacade Database { get; }

    IQueryable<T> Set<T>() where T : class;

    void Add<T>(T entity) where T : class;
    void Update<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;

    IQueryable<T> FromSqlRaw<T>(string sql, params object[] parameters) where T : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    [Obsolete("Avoid direct entity tracking. Will be removed in Stage 8.")]
    EntityEntry<T> Entry<T>(T entity) where T : class;
}