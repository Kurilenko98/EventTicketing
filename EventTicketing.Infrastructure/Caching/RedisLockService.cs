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
        ArgumentNullException.ThrowIfNull(connection);
        _database = connection.GetDatabase();
    }

    public async Task<string?> AcquireAsync(string key, TimeSpan duration, CancellationToken ct)
    {
        var token = Guid.NewGuid().ToString();

        // Обеспечиваем честную реакцию на CancellationToken на уровне приложения,
        // даже если внутренний конвейер StackExchange.Redis не использует его напрямую.
        bool acquired = await _database.StringSetAsync(key, token, duration, When.NotExists).WaitAsync(ct);

        return acquired ? token : null;
    }

    public async Task ReleaseAsync(string key, string lockToken)
    {
        // Вызов выполняется без передачи токенов отмены, гарантируя атомарное выполнение скрипта очистки
        await _database.ScriptEvaluateAsync(
            ReleaseLockScript,
            [new RedisKey(key)],
            [new RedisValue(lockToken)]);
    }
}