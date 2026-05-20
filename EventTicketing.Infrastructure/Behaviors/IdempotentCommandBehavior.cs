using System;
using System.Threading;
using System.Threading.Tasks;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Behaviors;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Behaviors;

public class IdempotentCommandBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IIdempotentMarker
{
    private readonly IIdempotencyService _idempotencyService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public IdempotentCommandBehavior(
        IIdempotencyService idempotencyService,
        IHttpContextAccessor httpContextAccessor)
    {
        _idempotencyService = idempotencyService;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null) return await next();

        var key = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException("Idempotency-Key header is required.");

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
                await _idempotencyService.FailAsync(key, ct);
        }
    }
}