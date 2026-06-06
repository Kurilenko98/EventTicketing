using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicketing.Infrastructure.Persistence;

internal sealed class EfTransaction : ITransaction
{
    private IDbContextTransaction? _inner;
    private readonly Action _onDispose;
    private int _disposedRef;

    public EfTransaction(IDbContextTransaction inner, Action onDispose)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _onDispose = onDispose;
    }

    public Task CommitAsync(CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.CommitAsync(ct);
    }

    public Task RollbackAsync(CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.RollbackAsync(ct);
    }

    public Task CreateSavepointAsync(string name, CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.CreateSavepointAsync(name, ct);
    }

    public Task RollbackToSavepointAsync(string name, CancellationToken ct)
    {
        ThrowIfDisposed();
        return _inner!.RollbackToSavepointAsync(name, ct);
    }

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

    private void ThrowIfDisposed()
    {
        if (_disposedRef != 0)
            throw new ObjectDisposedException(nameof(EfTransaction), "Transaction has been committed, rolled back, or disposed.");
    }
}