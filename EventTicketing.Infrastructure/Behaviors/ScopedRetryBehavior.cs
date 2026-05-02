using EventTicketing.Application.Common.Behaviors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Retry;

namespace EventTicketing.Infrastructure.Behaviors;

public class ScopedRetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IConcurrentCommand, IRequest<TResponse>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AsyncRetryPolicy _retryPolicy;

    public ScopedRetryBehavior(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
        _retryPolicy = Policy
            .Handle<DbUpdateConcurrencyException>()
            .WaitAndRetryAsync(
                3,
                attempt => TimeSpan.FromMilliseconds(100 * Math.Pow(2, attempt)));
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next();
        }
        catch (DbUpdateConcurrencyException)
        {
            return await _retryPolicy.ExecuteAsync(async ct =>
            {
                using var scope = _scopeFactory.CreateScope();

                // КРИТИЧЕСКОЕ ИСПРАВЛЕНИЕ: Разрешаем Handler напрямую.
                // Это позволяет избежать повторного входа в ScopedRetryBehavior и предотвращает рекурсию.
                var handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

                return await handler.Handle(request, ct);
            }, cancellationToken);
        }
    }
}