using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Options;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// Redis-backed implementation of <see cref="ICacheService"/>.
/// </summary>
public sealed class RedisCacheService : ICacheService
{
    private readonly IDatabase _database;
    private readonly string _instanceName;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// Initializes a new instance with the Redis connection and configuration.
    /// </summary>
    public RedisCacheService(
        IConnectionMultiplexer redisConnection,
        IOptions<RedisOptions> redisOptions,
        InfrastructureJsonOptions jsonOptions)
    {
        ArgumentNullException.ThrowIfNull(redisConnection);
        ArgumentNullException.ThrowIfNull(redisOptions);
        ArgumentNullException.ThrowIfNull(jsonOptions);

        _database = redisConnection.GetDatabase();
        _instanceName = redisOptions.Value.InstanceName ?? string.Empty;
        _jsonOptions = jsonOptions.SerializerOptions;
    }

    private string Prefixed(string key) => _instanceName + key;

    /// <inheritdoc/>
    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        string prefixedKey = Prefixed(key);

        try
        {
            RedisValue value = await _database.StringGetAsync(prefixedKey).WaitAsync(ct);
            return Deserialize<T>(value);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    /// <inheritdoc/>
    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        string prefixedKey = Prefixed(key);
        string serialized = JsonSerializer.Serialize(value, _jsonOptions);

        try
        {
            await _database.StringSetAsync(prefixedKey, serialized, expiration).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        string prefixedKey = Prefixed(key);

        try
        {
            await _database.KeyDeleteAsync(prefixedKey).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    /// <inheritdoc/>
    public async Task AddToTagSetAsync(string tag, string cacheKey, CancellationToken ct = default)
    {
        string fullTag = Prefixed(tag);
        string fullKey = Prefixed(cacheKey);

        var transaction = _database.CreateTransaction();
        _ = transaction.SetAddAsync(fullTag, fullKey);
        _ = transaction.KeyExpireAsync(fullTag, TimeSpan.FromDays(1));

        try
        {
            bool executed = await transaction.ExecuteAsync().WaitAsync(ct);
            if (!executed)
            {
                throw new RedisException($"Failed to execute Redis transaction for tag registration: {tag}");
            }
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    /// <inheritdoc/>
    public async Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        string fullTag = Prefixed(tag);
        // For high-load scenarios, replace SMEMBERS with SSCAN to avoid blocking the Redis thread.
        const string luaScript = @"
        local keys = redis.call('smembers', KEYS[1])
        for i = 1, #keys do
            redis.call('unlink', keys[i])
        end
        return redis.call('del', KEYS[1])";

        try
        {
            await _database.ScriptEvaluateAsync(
                luaScript,
                [fullTag],
                flags: CommandFlags.None).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    /// <inheritdoc/>
    public async Task<long> IncrementAsync(string key, CancellationToken ct = default)
    {
        string fullKey = Prefixed(key);

        try
        {
            return await _database.StringIncrementAsync(fullKey).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
    }

    private T? Deserialize<T>(RedisValue value)
    {
        if (!value.HasValue)
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(value!, _jsonOptions);
    }
}