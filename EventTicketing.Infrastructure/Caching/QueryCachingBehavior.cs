using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

//namespace EventTicketing.Application.Common.Behaviors;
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

        // 1. Первая попытка получить из кэша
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

        // 2. Попытка захватить распределённую блокировку с таймаутом
        // Внутри метода Handle, после первичного чтения кэша...

        string lockKey = $"lock:{cacheKey}";
        var deadline = _timeProvider.GetUtcNow().Add(LockTimeout);
        string? lockToken = null;

        try
        {
            // 1. Цикл ожидания и захвата блокировки
            while (_timeProvider.GetUtcNow() < deadline)
            {
                lockToken = await _distributedLock.AcquireAsync(lockKey, DbExecutionTtl, ct);
                if (lockToken is not null)
                {
                    break; // Блокировка успешно захвачена
                }

                await Task.Delay(LockRetryDelay, ct);

                // Повторная попытка чтения кэша, пока ждём
                var cachedDuringWait = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
                if (cachedDuringWait is not null)
                    return cachedDuringWait;
            }

            // Если вышли из цикла, а токен так и не получили — таймаут
            if (lockToken is null)
            {
                _logger.LogWarning("Distributed lock timeout for key {LockKey}", lockKey);
                return await next();
            }

            // 2. Double-check под защитой блокировки
            var cachedUnderLock = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cachedUnderLock is not null)
                return cachedUnderLock;

            _logger.LogInformation("Cache miss under lock for key {CacheKey}. Fetching from database.", cacheKey);
            var response = await next();

            if (response is not null)
            {
                await _cacheService.SetAsync(cacheKey, response, cachedQuery.Expiration, ct);
                var tag = _tagProvider?.GetTag(request);
                if (!string.IsNullOrEmpty(tag))
                {
                    await _cacheService.AddToTagSetAsync(tag, cacheKey, ct);
                }
            }

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred during distributed lock lifecycle or cache population for key {CacheKey}", cacheKey);
            return await next();
        }
        finally
        {
            // Гарантированное освобождение ресурса
            if (lockToken is not null)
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
    }
}