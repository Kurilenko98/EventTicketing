using System.Data;

namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Coordinates persistence of aggregate changes. Provides access to the
/// current database transaction.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Persists all pending changes tracked by the underlying persistence context.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Begins a new database transaction with the specified isolation level.
    /// </summary>
    Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken ct = default);

    /// <summary>
    /// The currently active transaction, or <c>null</c> if none was started.
    /// </summary>
    ITransaction? CurrentTransaction { get; }
}