using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Caching;

public class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICacheService _cacheService;
    private readonly ICacheTagProvider<TRequest>? _tagProvider;
    private readonly IDistributedLock _distributedLock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<QueryCachingBehavior<TRequest, TResponse>> _logger;

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LockRetryDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan DbExecutionTtl = TimeSpan.FromSeconds(15);

    public QueryCachingBehavior(
        ICacheService cacheService,
        IEnumerable<ICacheTagProvider<TRequest>> tagProviders,
        IDistributedLock distributedLock,
        TimeProvider timeProvider,
        ILogger<QueryCachingBehavior<TRequest, TResponse>> logger)
    {
        _cacheService = cacheService;
        _tagProvider = tagProviders.FirstOrDefault();
        _distributedLock = distributedLock;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not ICachedQuery<TResponse> cachedQuery || cachedQuery.BypassCache)
        {
            return await next();
        }

        string cacheKey = cachedQuery.CacheKey;
        if (request is IVersionedCacheKey versioned)
        {
            try
            {
                var version = await _cacheService.GetAsync<long?>(versioned.GetVersionKey(), ct) ?? 0;
                cacheKey = $"{versioned.GetBaseCacheKey()}:v{version}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to fetch cache version for key {VersionKey}. Falling back to database.", versioned.GetVersionKey());
                return await next();
            }
        }

        // 1. Первичное чтение из кэша
        try
        {
            var cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cached is not null) return cached;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cache provider error during primary read for key {CacheKey}. Falling back to database.", cacheKey);
            return await next();
        }

        // 2. Инфраструктурный этап управления распределённой блокировкой
        string lockKey = $"lock:{cacheKey}";
        var deadline = _timeProvider.GetUtcNow().Add(LockTimeout);
        string? lockToken = null;
        bool isLockAcquired = false;

        try
        {
            while (_timeProvider.GetUtcNow() < deadline)
            {
                lockToken = await _distributedLock.AcquireAsync(lockKey, DbExecutionTtl, ct);
                if (lockToken is not null)
                {
                    isLockAcquired = true;
                    break;
                }

                await Task.Delay(LockRetryDelay, ct);

                // Защита от Cache Stampede
                var cachedDuringWait = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
                if (cachedDuringWait is not null)
                {
                    return cachedDuringWait;
                }
            }

            if (!isLockAcquired || lockToken is null)
            {
                _logger.LogWarning("Distributed lock timeout for key {LockKey}. Proceeding to database without lock.", lockKey);
                return await next();
            }

            // Double-check под защитой распределённой блокировки
            var cachedUnderLock = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cachedUnderLock is not null)
            {
                await ReleaseLockSafeAsync(lockKey, lockToken, ct);
                return cachedUnderLock;
            }

            _logger.LogInformation("Cache miss under lock for key {CacheKey}. Fetching from database.", cacheKey);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Infrastructure failure during lock lifecycle for key {CacheKey}. Falling back to database.", cacheKey);

            if (lockToken is not null)
            {
                await ReleaseLockSafeAsync(lockKey, lockToken, ct);
            }

            return await next();
        }

        // 3. Изолированный вызов бизнес-логики (next)
        // Любое исключение пробросится выше, без повторных вызовов next()
        TResponse response;
        try
        {
            response = await next();
        }
        finally
        {
            if (isLockAcquired && lockToken is not null)
            {
                await ReleaseLockSafeAsync(lockKey, lockToken, ct);
            }
        }

        // 4. Попытка кэширования результата (не влияет на ответ)
        if (response is not null)
        {
            try
            {
                await _cacheService.SetAsync(cacheKey, response, cachedQuery.Expiration, ct);
                var tag = _tagProvider?.GetTag(request);
                if (!string.IsNullOrEmpty(tag))
                {
                    await _cacheService.AddToTagSetAsync(tag, cacheKey, ct);
                }
            }
            catch (Exception cacheEx)
            {
                _logger.LogWarning(cacheEx, "Failed to cache response for key {CacheKey}. Serving uncached.", cacheKey);
            }
        }

        return response;
    }

    private async Task ReleaseLockSafeAsync(string lockKey, string lockToken, CancellationToken ct)
    {
        try
        {
            await _distributedLock.ReleaseAsync(lockKey, lockToken, ct);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to release distributed lock for key {LockKey}", lockKey);
        }
    }
}