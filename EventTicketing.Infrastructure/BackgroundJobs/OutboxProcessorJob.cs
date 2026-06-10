using EventTicketing.Domain.Common;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Data;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Processes pending outbox messages in batches, ensuring exactly-once delivery
/// via inbox deduplication and atomic commits.
/// </summary>
public class OutboxProcessorJob
{
    private const int BatchSize = 20;
    private const int RecoveryTimeoutMinutes = 5;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxProcessorJob> _logger;
    private readonly IEventTypeRegistry _eventTypeRegistry;

    /// <summary>
    /// Initializes the job with the required dependencies.
    /// </summary>
    public OutboxProcessorJob(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<OutboxProcessorJob> logger,
        IEventTypeRegistry eventTypeRegistry)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _eventTypeRegistry = eventTypeRegistry;
    }

    /// <summary>
    /// Main processing loop. Recovers stale messages, then claims and processes
    /// batches until no more pending messages remain.
    /// </summary>
    public async Task ProcessAsync(CancellationToken ct = default)
    {
        await RecoverStaleMessagesAsync(ct);

        bool hasMore;
        do
        {
            var messageIds = await ClaimBatchAsync(ct);
            if (messageIds.Count == 0) break;

            foreach (var messageId in messageIds)
            {
                await ProcessSingleMessageWithIsolationAsync(messageId, ct);
            }

            hasMore = messageIds.Count == BatchSize;
        } while (hasMore);
    }

    private async Task<List<Guid>> ClaimBatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            // Status Pending guarantees RetryCount < MaxRetryCount (enforced by OutboxMessage).
            var messages = await db.OutboxMessages
                .FromSqlRaw(@"
                SELECT * FROM public.""OutboxMessages""
                WHERE ""Status"" = 'Pending'
                ORDER BY ""CreatedAt""
                LIMIT {0}
                FOR UPDATE SKIP LOCKED", BatchSize)
                .ToListAsync(ct);

            if (messages.Count == 0)
            {
                await tx.RollbackAsync(ct);
                return [];
            }

            var now = _timeProvider.GetUtcNow();
            foreach (var msg in messages)
            {
                msg.MarkAsProcessing(now);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return messages.Select(m => m.Id).ToList();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            _logger.LogError(ex, "Failed to claim outbox batch due to an infrastructure failure.");
            return [];
        }
    }

    private async Task ProcessSingleMessageWithIsolationAsync(Guid messageId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        var message = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == messageId, ct);
        if (message == null || message.Status != OutboxMessageStatus.Processing)
            return;

        try
        {
            var domainEvent = _eventTypeRegistry.Deserialize(message.Type, message.Data);

            // Data integrity guard: events with empty MessageId cannot be deduplicated.
            if (domainEvent is IHasMessageId hasMsg && hasMsg.MessageId == Guid.Empty)
            {
                _logger.LogCritical(
                    "Data integrity violation: Outbox message {OutboxId} contains domain event with empty MessageId. " +
                    "Message will be marked Failed and skipped.", messageId);

                message.MarkAsFailed("Data integrity violation: empty MessageId in domain event.");
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return;
            }

            // Architectural invariant: mediator.Publish executes within the open transaction,
            // so all InboxMessage additions and business entities are tracked together.
            await mediator.Publish(domainEvent, ct);

            message.MarkAsProcessed(_timeProvider.GetUtcNow());

            // Single commit point for all changes within the transaction.
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Outbox message {Id} successfully processed.", messageId);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            _logger.LogError(ex, "Outbox message {Id} processing failed. Transaction rolled back.", messageId);
            await MarkAsFailedIsolatedAsync(messageId, ex.ToString());
        }
    }

    private async Task MarkAsFailedIsolatedAsync(Guid messageId, string error)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var message = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == messageId);
            if (message != null)
            {
                message.MarkAsFailed(error);
                await db.SaveChangesAsync();

                if (message.Status == OutboxMessageStatus.Dead)
                {
                    _logger.LogCritical(
                        "Outbox message {Id} [Type: {MessageType}] permanently moved to Dead state. Error: {Error}",
                        messageId,
                        message.Type,
                        error);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Fatal failure: unable to persist failure state for message {Id}", messageId);
        }
    }

    private async Task RecoverStaleMessagesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var threshold = _timeProvider.GetUtcNow().AddMinutes(-RecoveryTimeoutMinutes);
        var affected = await db.OutboxMessages
            .Where(m => m.Status == OutboxMessageStatus.Processing && m.ProcessingStartedAt < threshold)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Status, OutboxMessageStatus.Pending)
                .SetProperty(m => m.ProcessingStartedAt, (DateTimeOffset?)null), ct);

        if (affected > 0)
            _logger.LogInformation("Recovered {Count} stale outbox messages", affected);
    }
}