using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace EventTicketing.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private EfTransaction? _currentTransactionWrapper;

    public UnitOfWork(AppDbContext context) => _context = context;
    public ITransaction? CurrentTransaction => _currentTransactionWrapper;

    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel level, CancellationToken ct)
    {
        if (_currentTransactionWrapper is not null)
            return _currentTransactionWrapper;

        var tx = await _context.Database.BeginTransactionAsync(level, ct);
        _currentTransactionWrapper = new EfTransaction(tx, () => _currentTransactionWrapper = null);
        return _currentTransactionWrapper;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct) => _context.SaveChangesAsync(ct);
}