using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// MediatR pipeline behavior that intercepts <see cref="ICachedQuery{TResponse}"/>
/// requests, checks the distributed cache, and on miss executes the handler
/// while holding a distributed lock to prevent a cache stampede.
/// Falls back to an in-memory cache if the distributed cache is unavailable.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICacheService _cacheService;
    private readonly ICacheTagProvider<TRequest>? _tagProvider;
    private readonly IDistributedLock _distributedLock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<QueryCachingBehavior<TRequest, TResponse>> _logger;
    private readonly IMemoryCache _localFallbackCache;
    private readonly KeyedLock<string> _keyedLock;

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LockRetryDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan DbExecutionTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan LocalLockTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LocalCacheTtl = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Initializes a new instance with the required caching infrastructure.
    /// </summary>
    public QueryCachingBehavior(
        ICacheService cacheService,
        IEnumerable<ICacheTagProvider<TRequest>> tagProviders,
        IDistributedLock distributedLock,
        TimeProvider timeProvider,
        ILogger<QueryCachingBehavior<TRequest, TResponse>> logger,
        IMemoryCache localFallbackCache,
        KeyedLock<string> keyedLock)
    {
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _tagProvider = tagProviders.FirstOrDefault();
        _distributedLock = distributedLock ?? throw new ArgumentNullException(nameof(distributedLock));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _localFallbackCache = localFallbackCache ?? throw new ArgumentNullException(nameof(localFallbackCache));
        _keyedLock = keyedLock ?? throw new ArgumentNullException(nameof(keyedLock));
    }

    /// <inheritdoc/>
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not ICachedQuery<TResponse> cachedQuery || cachedQuery.BypassCache)
            return await next();

        string cacheKey = cachedQuery.CacheKey;
        string? lockKey = null;
        string? lockToken = null;
        bool isLockAcquired = false;
        bool proceedWithLocalFallback = false;

        try
        {
            if (request is IVersionedCacheKey versioned)
            {
                var version = await _cacheService.GetAsync<long?>(versioned.GetVersionKey(), ct) ?? 0;
                cacheKey = $"{versioned.GetBaseCacheKey()}:v{version}";
            }

            var cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cached is not null)
                return cached;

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

            var cachedUnderLock = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cachedUnderLock is not null)
            {
                await ReleaseLockSafeAsync(lockKey, lockToken);
                return cachedUnderLock;
            }

            _logger.LogInformation("Cache miss under lock for key {CacheKey}. Fetching from database.", cacheKey);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogCritical(ex, "Distributed cache infrastructure failure for key {CacheKey}. Activating local in-memory fallback.", cacheKey);

            if (lockKey is not null && lockToken is not null)
                await ReleaseLockSafeAsync(lockKey, lockToken);

            if (string.IsNullOrEmpty(cacheKey) && request is IVersionedCacheKey v)
                cacheKey = v.GetBaseCacheKey();

            proceedWithLocalFallback = true;
        }

        if (proceedWithLocalFallback)
        {
            return await LocalFallbackAsync(cacheKey, next, ct);
        }

        TResponse response;
        try
        {
            response = await next();

            if (response is not null)
            {
                try
                {
                    await _cacheService.SetAsync(cacheKey, response, cachedQuery.Expiration, ct);
                    var tag = _tagProvider?.GetTag(request);
                    if (!string.IsNullOrEmpty(tag))
                        await _cacheService.AddToTagSetAsync(tag, cacheKey, ct);
                }
                catch (Exception cacheEx) when (cacheEx is not OperationCanceledException)
                {
                    _logger.LogWarning(cacheEx, "Failed to write back to distributed cache for key {CacheKey}. Serving uncached.", cacheKey);
                }
            }
        }
        finally
        {
            if (isLockAcquired && lockToken is not null)
                await ReleaseLockSafeAsync(lockKey!, lockToken);
        }

        return response;
    }

    private async Task<TResponse> LocalFallbackAsync(string cacheKey, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var localKey = $"local:{cacheKey}";

        if (_localFallbackCache.TryGetValue(localKey, out TResponse? localHit))
            return localHit!;

        IDisposable localLockToken;
        try
        {
            localLockToken = await _keyedLock.AcquireAsync(cacheKey, LocalLockTimeout, ct);
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Local fallback lock timeout for key {CacheKey}. Shedding load.", cacheKey);
            throw new ServiceUnavailableException("Service is temporarily overloaded. Please retry shortly.");
        }

        using (localLockToken)
        {
            if (_localFallbackCache.TryGetValue(localKey, out localHit))
                return localHit!;

            var response = await next();
            if (response is not null)
                _localFallbackCache.Set(localKey, response, LocalCacheTtl);

            return response;
        }
    }

    private async Task ReleaseLockSafeAsync(string lockKey, string lockToken)
    {
        try
        {
            await _distributedLock.ReleaseAsync(lockKey, lockToken);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to release distributed lock for key {LockKey} critically.", lockKey);
        }
    }
}