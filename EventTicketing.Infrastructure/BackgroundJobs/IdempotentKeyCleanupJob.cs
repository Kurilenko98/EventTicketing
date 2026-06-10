using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Scheduled job that removes old and stale idempotency records.
/// </summary>
public class IdempotentKeyCleanupJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<IdempotentKeyCleanupJob> _logger;
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(48);
    private static readonly TimeSpan StaleLockTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Initializes the job with required dependencies.
    /// </summary>
    public IdempotentKeyCleanupJob(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<IdempotentKeyCleanupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Deletes completed idempotency records older than 48 hours and records
    /// stuck in Processing state past their lock timeout.
    /// </summary>
    public async Task CleanupAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = _timeProvider.GetUtcNow();
        var oldThreshold = now.Subtract(MaxAge);
        var staleThreshold = now.Subtract(StaleLockTimeout);

        var deletedCompleted = await db.IdempotentRequests
            .Where(r => r.OccurredAt < oldThreshold)
            .ExecuteDeleteAsync(ct);

        var deletedStale = await db.IdempotentRequests
            .Where(r => r.Status == IdempotentRequestStatus.Processing && r.LockedUntil < staleThreshold)
            .ExecuteDeleteAsync(ct);

        if (deletedCompleted > 0 || deletedStale > 0)
        {
            _logger.LogInformation(
                "Idempotency cleanup: {Completed} completed, {Stale} stale processing records removed.",
                deletedCompleted, deletedStale);
        }
    }
}