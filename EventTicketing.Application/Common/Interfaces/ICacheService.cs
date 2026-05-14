using System;
using System.Threading;
using System.Threading.Tasks;

namespace EventTicketing.Application.Common.Interfaces;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task AddToTagSetAsync(string tag, string cacheKey, CancellationToken cancellationToken = default);
    Task InvalidateTagAsync(string tag, CancellationToken cancellationToken = default);
    Task<long> IncrementAsync(string key, CancellationToken cancellationToken = default);
}