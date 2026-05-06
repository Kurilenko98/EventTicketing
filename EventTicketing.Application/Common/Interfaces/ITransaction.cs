// src/EventTicketing.Application/Common/Interfaces/ITransaction.cs
namespace EventTicketing.Application.Common.Interfaces;

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
    Task RollbackAsync(CancellationToken cancellationToken = default);
}