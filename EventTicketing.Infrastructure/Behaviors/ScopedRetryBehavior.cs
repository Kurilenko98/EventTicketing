using System.Text.Json;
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

        // Политика настраивается один раз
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
            // Попытка №0: Работаем в текущем scope (наилучший случай)
            return await next();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Конфликт. Только теперь готовим иммутабельную копию
            var json = JsonSerializer.Serialize(request);
            var immutableRequest = JsonSerializer.Deserialize<TRequest>(json)
                ?? throw new InvalidOperationException("Serialization failed");

            // Запускаем цикл ретраев, где КАЖДАЯ попытка создает свой scope
            return await _retryPolicy.ExecuteAsync(async ct =>
            {
                using var scope = _scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();

                // Здесь мы больше не вызываем next(), а отправляем команду заново в шину
                return await sender.Send(immutableRequest, ct);
            }, cancellationToken);
        }
    }
}