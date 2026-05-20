using EventTicketing.Application.Common.Interfaces;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private readonly IDatabase _database;
    private readonly string _instanceName;
    private readonly JsonSerializerOptions _jsonOptions;

    public RedisCacheService(
        IConnectionMultiplexer redisConnection,
        IOptions<RedisOptions> redisOptions,
        IOptions<JsonSerializerOptions> jsonOptions)
    {
        _database = redisConnection.GetDatabase();
        _instanceName = redisOptions.Value.InstanceName;
        _jsonOptions = jsonOptions.Value; // единые настройки сериализации приложения
    }

    private string Prefixed(string key) => _instanceName + key;

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var value = await _database.StringGetAsync(Prefixed(key));
        return value.HasValue ? JsonSerializer.Deserialize<T>(value!, _jsonOptions) : default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        var serialized = JsonSerializer.Serialize(value, _jsonOptions);
        await _database.StringSetAsync(Prefixed(key), serialized, expiration);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        await _database.KeyDeleteAsync(Prefixed(key));
    }

    public async Task AddToTagSetAsync(string tag, string cacheKey, CancellationToken ct = default)
    {
        var fullTag = Prefixed(tag);
        var fullKey = Prefixed(cacheKey);

        var transaction = _database.CreateTransaction();
        _ = transaction.SetAddAsync(fullTag, fullKey);
        _ = transaction.KeyExpireAsync(fullTag, TimeSpan.FromDays(1));

        var success = await transaction.ExecuteAsync();
        if (!success)
        {
            throw new RedisException($"Failed to execute Redis transaction for tag registration: {tag}");
        }
    }

    public async Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        var fullTag = Prefixed(tag);
        var luaScript = @"
            local keys = redis.call('smembers', KEYS[1])
            for i = 1, #keys do
                redis.call('unlink', keys[i])
            end
            return redis.call('del', KEYS[1])";
        await _database.ScriptEvaluateAsync(luaScript, new RedisKey[] { fullTag });
    }

    public async Task<long> IncrementAsync(string key, CancellationToken ct = default)
    {
        return await _database.StringIncrementAsync(Prefixed(key));
    }
} 