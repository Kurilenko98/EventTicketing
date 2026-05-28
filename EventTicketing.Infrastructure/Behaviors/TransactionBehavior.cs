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

    // EventTicketing.Infrastructure/Behaviors/TransactionBehavior.cs (фрагмент)
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        // Если запрос уже обрабатывается идемпотентным поведением (которое само открывает транзакцию),
        // не пытаемся открывать вторую транзакцию.
        if (request is IIdempotentRequest)
        {
            return await next();
        }

        // Стандартная логика для обычных ITransactionalCommand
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