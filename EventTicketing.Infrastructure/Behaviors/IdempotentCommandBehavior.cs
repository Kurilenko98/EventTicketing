using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace EventTicketing.Infrastructure.Behaviors;

public class IdempotentCommandBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IIdempotentRequest
{
    private readonly IIdempotencyService _idempotencyService;

    public IdempotentCommandBehavior(IIdempotencyService idempotencyService)
    {
        _idempotencyService = idempotencyService;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var key = request.IdempotencyKey;

        // Defensive check на случай, если валидация не сработала
        if (string.IsNullOrEmpty(key))
        {
            throw new ValidationException(new[]
            {
                new ValidationFailure(nameof(request.IdempotencyKey),
                    "Idempotency key missing from pipeline execution context.")
            });
        }

        var result = await _idempotencyService.TryStartAsync(key, typeof(TResponse), ct);

        if (result.Conflict)
            throw new IdempotencyConflictException(key);

        if (result.ExistingResponse is not null)
            return (TResponse)result.ExistingResponse;

        bool completed = false;
        try
        {
            var response = await next();
            await _idempotencyService.CompleteAsync(key, response, ct);
            completed = true;
            return response;
        }
        finally
        {
            if (!completed)
                // FailAsync is intentionally empty: TransactionBehavior's rollback
                // will automatically remove the "null" placeholder from PostgreSQL.
                await _idempotencyService.FailAsync(key, ct);
        }
    }
}