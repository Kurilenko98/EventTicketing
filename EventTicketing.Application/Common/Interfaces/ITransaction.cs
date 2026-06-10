namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Represents a database transaction obtained from <see cref="IUnitOfWork"/>.
/// </summary>
public interface ITransaction : IAsyncDisposable
{
    /// <summary>
    /// Commits the transaction.
    /// </summary>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Rolls back the transaction.
    /// </summary>
    Task RollbackAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a savepoint inside the current transaction.
    /// </summary>
    Task CreateSavepointAsync(string savepointName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rolls back to the specified savepoint.
    /// </summary>
    Task RollbackToSavepointAsync(string savepointName, CancellationToken cancellationToken = default);
}