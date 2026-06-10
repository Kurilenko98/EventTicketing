namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Abstraction over the distributed cache (Redis).
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Retrieves a cached value by its key.
    /// </summary>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a value in the cache with an optional expiration time.
    /// </summary>
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a single cache entry.
    /// </summary>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a cache key to a tag set for later bulk invalidation.
    /// The tag set itself has a fixed TTL of 1 day.
    /// </summary>
    Task AddToTagSetAsync(string tag, string cacheKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invalidates all cache entries belonging to the specified tag.
    /// Uses a Lua script to atomically delete all members and the set itself.
    /// </summary>
    Task InvalidateTagAsync(string tag, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically increments a numeric cache value and returns the new value.
    /// Used for event-list versioning.
    /// </summary>
    Task<long> IncrementAsync(string key, CancellationToken cancellationToken = default);
}