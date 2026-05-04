using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Application.Common.Behaviors;

public class QueryCachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICachedQuery<TResponse>
{
    private readonly ICacheService _cacheService;
    private readonly ICacheTagProvider<TRequest>? _tagProvider;
    private readonly ILogger<QueryCachingBehavior<TRequest, TResponse>> _logger;

    public QueryCachingBehavior(
        ICacheService cacheService,
        IEnumerable<ICacheTagProvider<TRequest>> tagProviders,
        ILogger<QueryCachingBehavior<TRequest, TResponse>> logger)
    {
        _cacheService = cacheService;
        _tagProvider = tagProviders.FirstOrDefault(); // или взять композит, если несколько
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request.BypassCache)
        {
            _logger.LogDebug("Cache bypassed for {RequestType} with key {CacheKey}", typeof(TRequest).Name, request.CacheKey);
            return await next();
        }

        var cached = await _cacheService.GetAsync<TResponse>(request.CacheKey, cancellationToken);
        if (cached is not null)
        {
            _logger.LogDebug("Cache hit for key {CacheKey}", request.CacheKey);
            return cached;
        }

        var response = await next();

        if (response is not null)
        {
            await _cacheService.SetAsync(request.CacheKey, response, request.Expiration, cancellationToken);

            var tag = _tagProvider?.GetTag(request);
            if (!string.IsNullOrEmpty(tag))
            {
                await _cacheService.AddToTagSetAsync(tag, request.CacheKey, cancellationToken);
            }
        }

        return response;
    }
}