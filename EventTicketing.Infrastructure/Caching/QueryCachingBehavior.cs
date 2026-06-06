using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Caching;

public sealed class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICacheService _cacheService;
    private readonly ICacheTagProvider<TRequest>? _tagProvider;
    private readonly IDistributedLock _distributedLock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<QueryCachingBehavior<TRequest, TResponse>> _logger;
    private readonly IMemoryCache _localFallbackCache;

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LockRetryDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan DbExecutionTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan LocalLockTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LocalCacheTtl = TimeSpan.FromSeconds(15);

    private readonly KeyedLock<string> _keyedLock;

    public QueryCachingBehavior(
        ICacheService cacheService,
        IEnumerable<ICacheTagProvider<TRequest>> tagProviders,
        IDistributedLock distributedLock,
        TimeProvider timeProvider,
        ILogger<QueryCachingBehavior<TRequest, TResponse>> logger,
        IMemoryCache localFallbackCache,
        KeyedLock<string> keyedLock) // добавлен
    {
        _cacheService = cacheService;
        _tagProvider = tagProviders.FirstOrDefault();
        _distributedLock = distributedLock;
        _timeProvider = timeProvider;
        _logger = logger;
        _localFallbackCache = localFallbackCache;
        _keyedLock = keyedLock;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not ICachedQuery<TResponse> cachedQuery || cachedQuery.BypassCache)
            return await next();

        string cacheKey = cachedQuery.CacheKey;
        string? lockKey = null;
        string? lockToken = null;
        bool isLockAcquired = false;

        try
        {
            // Контур 1: Разрешение версионированного ключа
            if (request is IVersionedCacheKey versioned)
            {
                var version = await _cacheService.GetAsync<long?>(versioned.GetVersionKey(), ct) ?? 0;
                cacheKey = $"{versioned.GetBaseCacheKey()}:v{version}";
            }

            // Контур 2: Первичное чтение из распределенного кэша
            var cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cached is not null)
                return cached;

            // Контур 3: Управление распределенной блокировкой
            lockKey = $"lock:{cacheKey}";
            var deadline = _timeProvider.GetUtcNow().Add(LockTimeout);

            while (_timeProvider.GetUtcNow() < deadline)
            {
                lockToken = await _distributedLock.AcquireAsync(lockKey, DbExecutionTtl, ct);
                if (lockToken is not null)
                {
                    isLockAcquired = true;
                    break;
                }

                await Task.Delay(LockRetryDelay, ct);

                var cachedDuringWait = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
                if (cachedDuringWait is not null)
                    return cachedDuringWait;
            }

            if (!isLockAcquired || lockToken is null)
            {
                _logger.LogWarning("Distributed lock timeout for key {LockKey}. Proceeding to database without lock.", lockKey);
                return await next();
            }

            // Double-check под распределенной блокировкой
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
            _logger.LogCritical(ex, "Distributed cache infrastructure failure for key {CacheKey}. Activating local in-memory fallback.", cacheKey);

            if (lockKey is not null && lockToken is not null)
                await ReleaseLockSafeAsync(lockKey, lockToken, ct);

            // Страховка на случай падения во время IVersionedCacheKey, когда cacheKey еще не сформирован
            if (string.IsNullOrEmpty(cacheKey) && request is IVersionedCacheKey v)
            {
                cacheKey = v.GetBaseCacheKey();
            }

            return await LocalFallbackAsync(cacheKey, next, ct);
        }

        // Вызов бизнес-логики (next) изолирован от catch-блока инфраструктуры кэша.
        TResponse response;
        try
        {
            response = await next();
        }
        finally
        {
            if (isLockAcquired && lockToken is not null)
                await ReleaseLockSafeAsync(lockKey, lockToken, ct);
        }

        // Попытка асинхронного сохранения в распределенный кэш
        if (response is not null)
        {
            try
            {
                await _cacheService.SetAsync(cacheKey, response, cachedQuery.Expiration, ct);
                var tag = _tagProvider?.GetTag(request);
                if (!string.IsNullOrEmpty(tag))
                    await _cacheService.AddToTagSetAsync(tag, cacheKey, ct);
            }
            catch (Exception cacheEx)
            {
                _logger.LogWarning(cacheEx, "Failed to write back to distributed cache for key {CacheKey}. Serving uncached.", cacheKey);
            }
        }

        return response;
    }

    private async Task<TResponse> LocalFallbackAsync(string cacheKey, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var localKey = $"local:{cacheKey}";

        if (_localFallbackCache.TryGetValue(localKey, out TResponse? localHit))
            return localHit!;

        IDisposable lockToken;
        try
        {
            lockToken = await _keyedLock.AcquireAsync(cacheKey, LocalLockTimeout, ct);
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Local fallback lock timeout for key {CacheKey}. Shedding load.", cacheKey);
            throw new ServiceUnavailableException("Service is temporarily overloaded. Please retry shortly.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Local fallback lock acquisition was cancelled for key {CacheKey}.", cacheKey);
            throw;
        }

        using (lockToken)
        {
            if (_localFallbackCache.TryGetValue(localKey, out localHit))
                return localHit!;

            var response = await next();
            if (response is not null)
                _localFallbackCache.Set(localKey, response, LocalCacheTtl);

            return response;
        }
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