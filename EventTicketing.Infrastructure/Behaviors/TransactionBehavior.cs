using System.Data;
using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using MediatR;

namespace EventTicketing.Infrastructure.Behaviors;

public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ITransactionalCommand
{
    private readonly IApplicationDbContext _dbContext;

    public TransactionBehavior(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (_dbContext.CurrentTransaction is not null)
            return await next();

        await using var tx = await _dbContext.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var response = await next();
            await tx.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }
}