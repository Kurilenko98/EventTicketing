using EventTicketing.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly IConnectionMultiplexer _redisConnection;

    public RedisCacheService(IDistributedCache cache, IConnectionMultiplexer redisConnection)
    {
        _cache = cache;
        _redisConnection = redisConnection;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var data = await _cache.GetStringAsync(key, cancellationToken);
        return data == null ? default : JsonSerializer.Deserialize<T>(data);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var options = new DistributedCacheEntryOptions();
        if (expiration.HasValue)
            options.AbsoluteExpirationRelativeToNow = expiration;

        var data = JsonSerializer.Serialize(value);
        await _cache.SetStringAsync(key, data, options, cancellationToken);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveAsync(key, cancellationToken);
    }

    public async Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        // Префикс '*' гарантирует удаление ключей независимо от InstanceName IDistributedCache
        var searchPattern = pattern.StartsWith("*") ? pattern : $"*{pattern}";

        var endpoints = _redisConnection.GetEndPoints();
        foreach (var endpoint in endpoints)
        {
            var server = _redisConnection.GetServer(endpoint);
            await foreach (var key in server.KeysAsync(pattern: searchPattern))
            {
                await _redisConnection.GetDatabase().KeyDeleteAsync(key);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}