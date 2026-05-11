using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Application.Common.Behaviors;

public class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICachedQuery<TResponse>
{
    private readonly ICacheService _cacheService;
    private readonly ICacheTagProvider<TRequest>? _tagProvider;
    private readonly IDistributedLock _distributedLock;
    private readonly ILogger<QueryCachingBehavior<TRequest, TResponse>> _logger;

    public QueryCachingBehavior(
        ICacheService cacheService,
        IEnumerable<ICacheTagProvider<TRequest>> tagProviders,
        IDistributedLock distributedLock,
        ILogger<QueryCachingBehavior<TRequest, TResponse>> logger)
    {
        _cacheService = cacheService;
        _tagProvider = tagProviders.FirstOrDefault();
        _distributedLock = distributedLock;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request.BypassCache)
        {
            _logger.LogDebug("Cache bypassed for {RequestType} with key {CacheKey}", typeof(TRequest).Name, request.CacheKey);
            return await next();
        }

        // 1. Попытка получить из кэша
        var cached = await _cacheService.GetAsync<TResponse>(request.CacheKey, cancellationToken);
        if (cached is not null)
        {
            _logger.LogDebug("Cache hit for key {CacheKey}", request.CacheKey);
            return cached;
        }

        // 2. Попытка захватить блокировку
        bool lockAcquired = await _distributedLock.AcquireAsync($"lock:{request.CacheKey}", TimeSpan.FromSeconds(5), cancellationToken);
        if (!lockAcquired)
        {
            // Ждём, пока владелец блокировки заполнит кэш
            for (int i = 0; i < 5; i++)
            {
                await Task.Delay(100 * (i + 1), cancellationToken);
                cached = await _cacheService.GetAsync<TResponse>(request.CacheKey, cancellationToken);
                if (cached is not null)
                {
                    _logger.LogDebug("Cache refilled by another waiter, returning for key {CacheKey}", request.CacheKey);
                    return cached;
                }
            }
            // Если после всех попыток кэш пуст – выполняем запрос без блокировки (fallback)
            _logger.LogWarning("Lock wait expired, executing request without cache for key {CacheKey}", request.CacheKey);
            return await next();
        }

        try
        {
            // Повторная проверка после захвата блокировки (вдруг уже заполнен)
            cached = await _cacheService.GetAsync<TResponse>(request.CacheKey, cancellationToken);
            if (cached is not null)
                return cached;

            var response = await next();
            if (response is not null)
            {
                await _cacheService.SetAsync(request.CacheKey, response, request.Expiration, cancellationToken);
                var tag = _tagProvider?.GetTag(request);
                if (!string.IsNullOrEmpty(tag))
                    await _cacheService.AddToTagSetAsync(tag, request.CacheKey, cancellationToken);
            }
            return response;
        }
        finally
        {
            await _distributedLock.ReleaseAsync($"lock:{request.CacheKey}", cancellationToken);
        }
    }
}