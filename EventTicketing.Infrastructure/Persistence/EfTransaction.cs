using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicketing.Infrastructure.Persistence;

internal sealed class EfTransaction : ITransaction
{
    private IDbContextTransaction? _inner;
    private readonly Action _onDispose;

    public EfTransaction(IDbContextTransaction inner, Action onDispose)
    {
        _inner = inner;
        _onDispose = onDispose;
    }

    public Task CommitAsync(CancellationToken ct) => _inner!.CommitAsync(ct);
    public Task RollbackAsync(CancellationToken ct) => _inner!.RollbackAsync(ct);
    public Task CreateSavepointAsync(string name, CancellationToken ct) => _inner!.CreateSavepointAsync(name, ct);
    public Task RollbackToSavepointAsync(string name, CancellationToken ct) => _inner!.RollbackToSavepointAsync(name, ct);

    public async ValueTask DisposeAsync()
    {
        if (_inner is not null)
        {
            await _inner.DisposeAsync();
            _inner = null;
            _onDispose();
        }
    }
}