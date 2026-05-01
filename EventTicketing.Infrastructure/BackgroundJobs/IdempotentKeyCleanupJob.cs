using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class IdempotentKeyCleanupJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<IdempotentKeyCleanupJob> _logger;
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(48);

    public IdempotentKeyCleanupJob(IServiceScopeFactory scopeFactory, ILogger<IdempotentKeyCleanupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task CleanupAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var threshold = DateTime.UtcNow.Subtract(MaxAge);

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