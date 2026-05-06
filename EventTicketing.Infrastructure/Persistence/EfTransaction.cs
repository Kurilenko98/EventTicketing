using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace EventTicketing.Infrastructure.Persistence;

internal sealed class EfTransaction : ITransaction
{
    private readonly IDbContextTransaction _inner;

    public EfTransaction(IDbContextTransaction inner) => _inner = inner;

    public Task CommitAsync(CancellationToken ct) => _inner.CommitAsync(ct);
    public Task RollbackAsync(CancellationToken ct) => _inner.RollbackAsync(ct);

    public async ValueTask DisposeAsync() => await _inner.DisposeAsync();
}