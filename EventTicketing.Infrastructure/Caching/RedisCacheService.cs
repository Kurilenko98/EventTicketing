using EventTicketing.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _cache;
    private readonly IConnectionMultiplexer _redisConnection;
    private readonly string _instanceName;

    private IDatabase Database => _redisConnection.GetDatabase();

    public RedisCacheService(
        IDistributedCache cache,
        IConnectionMultiplexer redisConnection,
        IOptions<RedisCacheOptions> redisOptions)
    {
        _cache = cache;
        _redisConnection = redisConnection;
        _instanceName = redisOptions.Value.InstanceName ?? string.Empty;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var data = await _cache.GetStringAsync(key, ct);
        return data == null ? default : JsonSerializer.Deserialize<T>(data);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        var options = new DistributedCacheEntryOptions();
        if (expiration.HasValue)
            options.AbsoluteExpirationRelativeToNow = expiration;
        var data = JsonSerializer.Serialize(value);
        await _cache.SetStringAsync(key, data, options, ct);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        await _cache.RemoveAsync(key, ct);
    }

    public async Task AddToTagSetAsync(string tag, string cacheKey, CancellationToken ct = default)
    {
        var fullTag = _instanceName + tag;
        var fullKey = _instanceName + cacheKey;
        var transaction = Database.CreateTransaction();
        _ = transaction.SetAddAsync(fullTag, fullKey);
        _ = transaction.KeyExpireAsync(fullTag, TimeSpan.FromDays(1));
        await transaction.ExecuteAsync();
    }

    public async Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        var fullTag = _instanceName + tag;
        var luaScript = @"
            local keys = redis.call('smembers', KEYS[1])
            for i = 1, #keys do
                redis.call('unlink', keys[i])
            end
            return redis.call('del', KEYS[1])";
        await Database.ScriptEvaluateAsync(luaScript, new RedisKey[] { fullTag });
    }
    public async Task<long> IncrementAsync(string key, CancellationToken ct = default)
    {
        var fullKey = _instanceName + key;
        return await Database.StringIncrementAsync(fullKey);
    }
}