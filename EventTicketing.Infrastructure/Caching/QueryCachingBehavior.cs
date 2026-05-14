using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Application.Common.Behaviors;

public class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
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

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not ICachedQuery<TResponse> cachedQuery || cachedQuery.BypassCache)
        {
            return await next();
        }

        string cacheKey = cachedQuery.CacheKey;
        if (request is IVersionedCacheKey versioned)
        {
            var version = await _cacheService.GetAsync<long?>(versioned.GetVersionKey(), ct) ?? 0;
            cacheKey = $"{versioned.GetBaseCacheKey()}:v{version}";
        }

        var cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
        if (cached is not null) return cached;

        string lockKey = $"lock:{cacheKey}";
        var lockLeaseTime = TimeSpan.FromSeconds(30);

        while (!ct.IsCancellationRequested)
        {
            bool lockAcquired = await _distributedLock.AcquireAsync(lockKey, lockLeaseTime, ct);
            if (lockAcquired)
            {
                try
                {
                    cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
                    if (cached is not null) return cached;

                    _logger.LogInformation("Cache miss for key {CacheKey}. Fetching from database.", cacheKey);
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
                finally
                {
                    await _distributedLock.ReleaseAsync(lockKey, ct);
                }
            }

            _logger.LogDebug("Lock {LockKey} is busy. Waiting...", lockKey);
            await Task.Delay(TimeSpan.FromMilliseconds(200), ct);

            cached = await _cacheService.GetAsync<TResponse>(cacheKey, ct);
            if (cached is not null) return cached;
        }

        throw new OperationCanceledException("Distributed lock acquisition failed or was aborted via CancellationToken.", ct);
    }
}