using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Scheduled job that removes outbox messages older than 7 days that have
/// already been processed.
/// </summary>
public class CleanupOldOutboxMessagesJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CleanupOldOutboxMessagesJob> _logger;
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    /// <summary>
    /// Initializes the job with required dependencies.
    /// </summary>
    public CleanupOldOutboxMessagesJob(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<CleanupOldOutboxMessagesJob> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Deletes processed outbox messages whose <see cref="OutboxMessage.CreatedAt"/>
    /// timestamp is older than 7 days.
    /// </summary>
    public async Task CleanupAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var threshold = _timeProvider.GetUtcNow().UtcDateTime.Subtract(MaxAge);

        var deleted = await db.OutboxMessages
            .Where(m => m.ProcessedAt != null && m.CreatedAt < threshold)
            .ExecuteDeleteAsync(ct);

        if (deleted > 0)
            _logger.LogInformation("Cleaned up {Count} old outbox messages.", deleted);
    }
}