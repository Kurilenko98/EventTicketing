using EventTicketing.Application.Common.Interfaces;
using StackExchange.Redis;

namespace EventTicketing.Infrastructure.Caching;

public class RedisLockService : IDistributedLock
{
    private readonly IDatabase _database;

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

    public async Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct)
    {
        // Генерируем новый токен для каждого захвата
        var token = Guid.NewGuid().ToString();
        bool acquired = await _database.StringSetAsync(key, token, duration, When.NotExists);
        return acquired ? token : null;
    }

    public async Task ReleaseAsync(string key, string lockToken, CancellationToken ct)
    {
        await _database.ScriptEvaluateAsync(
            ReleaseLockScript,
            new RedisKey[] { new RedisKey(key) },
            new RedisValue[] { new RedisValue(lockToken) });
    }
}