using EventTicketing.Application.Common.Interfaces;
using StackExchange.Redis;

namespace EventTicketing.Infrastructure.Caching;

public class RedisLockService : IDistributedLock
{
    private readonly IDatabase _database;
    private readonly string _lockToken = Guid.NewGuid().ToString();

    private const string ReleaseLockScript = @"
        if redis.call('get', KEYS[1]) == ARGV[1] then
            return redis.call('del', KEYS[1])
        else
            return 0
        end";

    public RedisLockService(IConnectionMultiplexer connection)
    {
        _database = connection.GetDatabase();
    }

    public async Task<bool> AcquireAsync(string key, TimeSpan duration, CancellationToken ct)
    {
        return await _database.StringSetAsync(key, _lockToken, duration, When.NotExists);
    }

    public async Task ReleaseAsync(string key, CancellationToken ct)
    {
        await _database.ScriptEvaluateAsync(
            ReleaseLockScript,
            [new RedisKey(key)],
            [new RedisValue(_lockToken)]);
    }
}