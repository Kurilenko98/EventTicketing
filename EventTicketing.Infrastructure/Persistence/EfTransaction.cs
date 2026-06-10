using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicketing.Infrastructure.Persistence;

/// <summary>
/// Wraps an EF Core <see cref="IDbContextTransaction"/> to implement
/// <see cref="ITransaction"/>, providing savepoint support and disposable
/// cleanup.
/// </summary>
internal sealed class EfTransaction : ITransaction
{
    private IDbContextTransaction? _inner;
    private readonly Action _onDispose;
    private int _disposedRef;

    /// <summary>
    /// Initializes a new instance with the underlying transaction and a cleanup callback.
    /// </summary>
    public EfTransaction(IDbContextTransaction inner, Action onDispose)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _onDispose = onDispose;
    }

    /// <inheritdoc/>
    public Task CommitAsync(CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.CommitAsync(ct);
    }

    /// <inheritdoc/>
    public Task RollbackAsync(CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.RollbackAsync(ct);
    }

    /// <inheritdoc/>
    public Task CreateSavepointAsync(string name, CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.CreateSavepointAsync(name, ct);
    }

    /// <inheritdoc/>
    public Task RollbackToSavepointAsync(string name, CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.RollbackToSavepointAsync(name, ct);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposedRef, 1) != 0)
            return;

        if (_inner is not null)
        {
            await _inner.DisposeAsync();
            _inner = null;
        }

        _onDispose();
    }

    /// <summary>
    /// Throws <see cref="ObjectDisposedException"/> if the transaction has already been
    /// committed, rolled back, or disposed.
    /// </summary>
    private void ThrowIfDisposed()
    {
        if (_disposedRef != 0)
            throw new ObjectDisposedException(nameof(EfTransaction), "Transaction has been committed, rolled back, or disposed.");
    }
}