using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace EventTicketing.Infrastructure.Persistence;

/// <summary>
/// Implementation of <see cref="IUnitOfWork"/> that wraps the EF Core
/// <see cref="DbContext"/>.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private EfTransaction? _currentTransactionWrapper;

    /// <summary>
    /// Initializes a new instance with the application database context.
    /// </summary>
    public UnitOfWork(AppDbContext context) => _context = context;

    /// <inheritdoc/>
    public ITransaction? CurrentTransaction => _currentTransactionWrapper;

    /// <inheritdoc/>
    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel level, CancellationToken ct)
    {
        if (_currentTransactionWrapper is not null)
            return _currentTransactionWrapper;

        var tx = await _context.Database.BeginTransactionAsync(level, ct);
        _currentTransactionWrapper = new EfTransaction(tx, () => _currentTransactionWrapper = null);
        return _currentTransactionWrapper;
    }

    /// <inheritdoc/>
    public Task<int> SaveChangesAsync(CancellationToken ct) => _context.SaveChangesAsync(ct);
}