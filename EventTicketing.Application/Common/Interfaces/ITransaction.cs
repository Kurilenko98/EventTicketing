namespace EventTicketing.Application.Common.Interfaces;

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
    Task RollbackAsync(CancellationToken cancellationToken = default);
    Task CreateSavepointAsync(string savepointName, CancellationToken cancellationToken = default);
    Task RollbackToSavepointAsync(string savepointName, CancellationToken cancellationToken = default);
}