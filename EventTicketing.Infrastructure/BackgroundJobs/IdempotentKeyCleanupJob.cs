using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class IdempotentKeyCleanupJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<IdempotentKeyCleanupJob> _logger;
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(48);

    public IdempotentKeyCleanupJob(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<IdempotentKeyCleanupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task CleanupAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var threshold = _timeProvider.GetUtcNow().UtcDateTime.Subtract(MaxAge);

        var deletedRequests = await db.IdempotentRequests
            .Where(r => r.OccurredAt < threshold)
            .ExecuteDeleteAsync(ct);

        var deletedInbox = await db.InboxMessages
            .Where(m => m.ProcessedAt < threshold)
            .ExecuteDeleteAsync(ct);

        if (deletedRequests > 0 || deletedInbox > 0)
        {
            _logger.LogInformation(
                "Cleanup completed: {RequestCount} idempotent keys and {InboxCount} inbox messages removed.",
                deletedRequests, deletedInbox);
        }
    }
}