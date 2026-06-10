using EventTicketing.Application.Common.Interfaces;
using StackExchange.Redis;

namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// Redis-based implementation of <see cref="IDistributedLock"/>.
/// </summary>
public class RedisLockService : IDistributedLock
{
    private readonly IDatabase _database;

    private const string ReleaseLockScript = @"
        if redis.call('get', KEYS[1]) == ARGV[1] then
            return redis.call('del', KEYS[1])
        else
            return 0
        end";

    /// <summary>
    /// Initializes a new instance with the Redis connection.
    /// </summary>
    public RedisLockService(IConnectionMultiplexer connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _database = connection.GetDatabase();
    }

    /// <inheritdoc/>
    public async Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct)
    {
        var token = Guid.NewGuid().ToString();

        bool acquired = await _database.StringSetAsync(key, token, duration, When.NotExists).WaitAsync(ct);

        return acquired ? token : null;
    }

    /// <inheritdoc/>
    public async Task ReleaseAsync(string key, string lockToken)
    {
        // CancellationToken.None is used intentionally to guarantee lock release
        // even when the parent operation is cancelled.
        await _database.ScriptEvaluateAsync(
            ReleaseLockScript,
            [new RedisKey(key)],
            [new RedisValue(lockToken)]);
    }
}