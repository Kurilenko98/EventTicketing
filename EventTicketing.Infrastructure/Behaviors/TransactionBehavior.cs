using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using System.Data;

namespace EventTicketing.Infrastructure.Behaviors;

public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ITransactionalCommand
{
    private readonly IApplicationDbContext _context;

    public TransactionBehavior(IApplicationDbContext context) => _context = context;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (_context.CurrentTransaction is not null)
            return await next();

        await using var tx = await _context.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var response = await next();
            await tx.CommitAsync(ct);
            return response;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}