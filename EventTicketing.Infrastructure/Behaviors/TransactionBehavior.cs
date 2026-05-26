using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using MediatR;
using System.Data;

namespace EventTicketing.Infrastructure.Behaviors;

public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ITransactionalCommand
{
    private readonly IUnitOfWork _uow;

    public TransactionBehavior(IUnitOfWork uow) => _uow = uow;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (_uow.CurrentTransaction is not null)
            return await next();

        await using var tx = await _uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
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