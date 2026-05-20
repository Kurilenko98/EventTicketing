using EventTicketing.Application.Common.Models;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Data;

namespace EventTicketing.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    IQueryable<T> Query<T>() where T : class;      // AsNoTracking — для чтения
    IQueryable<T> Set<T>() where T : class;        // с трекингом — для команд
    Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class;
    Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class;
    Task<PaginatedList<T>> ToPaginatedListAsync<T>(IQueryable<T> query, int pageNumber, int pageSize, CancellationToken ct) where T : class;

    void Add<T>(T entity) where T : class;
    void Update<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<ITransaction> BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken = default);
    ITransaction? CurrentTransaction { get; }

    /// <summary>
    /// Executes a raw SQL command against the database.
    /// </summary>
    Task<int> ExecuteSqlAsync(FormattableString sql, CancellationToken ct = default);
}
