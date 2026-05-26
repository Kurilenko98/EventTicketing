using System.Data;

namespace EventTicketing.Application.Common.Interfaces;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken ct = default);
    ITransaction? CurrentTransaction { get; }
}