using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class OutboxProcessorJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessorJob> _logger;
    private readonly TimeProvider _timeProvider;

    public OutboxProcessorJob(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxProcessorJob> logger,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task ProcessAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var messages = await context.OutboxMessages
    .FromSqlRaw(@"
        SELECT * FROM public.""OutboxMessages""
        WHERE ""ProcessedAt"" IS NULL AND ""RetryCount"" < 3
        ORDER BY ""CreatedAt""
        LIMIT 100
        FOR UPDATE SKIP LOCKED")
    .ToListAsync(cancellationToken);

        if (messages.Count == 0)
            return;

        foreach (var message in messages)
        {
            using var messageScope = _scopeFactory.CreateScope();
            var messageContext = messageScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mediator = messageScope.ServiceProvider.GetRequiredService<IMediator>();

            try
            {
                var alreadyProcessed = await messageContext.InboxMessages
                    .AsNoTracking()
                    .AnyAsync(m => m.Id == message.Id, cancellationToken);

                if (alreadyProcessed)
                {
                    _logger.LogDebug("Outbox message {MessageId} already processed (found in Inbox). Skipping.", message.Id);
                    message.MarkAsProcessed(_timeProvider);
                    messageContext.Entry(message).State = EntityState.Modified;
                    await messageContext.SaveChangesAsync(cancellationToken);
                    continue;
                }

                object domainEvent;
                try
                {
                    domainEvent = EventTypeRegistry.Deserialize(message.Type, message.Data);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to deserialize Outbox message {MessageId}", message.Id);
                    message.MarkAsFailed($"Deserialization error: {ex}");
                    if (message.RetryCount >= 3)
                        _logger.LogCritical("Outbox message {MessageId} moved to dead letter after retries", message.Id);
                    messageContext.Entry(message).State = EntityState.Modified;
                    await messageContext.SaveChangesAsync(cancellationToken);
                    continue;
                }

                await using var tx = await messageContext.Database.BeginTransactionAsync(cancellationToken);
                await mediator.Publish(domainEvent, cancellationToken);
                messageContext.InboxMessages.Add(new InboxMessage(message.Id, message.Type, _timeProvider.GetUtcNow().UtcDateTime));
                message.MarkAsProcessed(_timeProvider);
                await messageContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                _logger.LogInformation("Processed outbox message {MessageId}", message.Id);
            }
            catch (Exception ex)
            {
                message.MarkAsFailed(ex.ToString());
                if (message.RetryCount >= 3)
                    _logger.LogCritical("Outbox message {MessageId} moved to dead letter after {Retries} retries", message.Id, message.RetryCount);
                _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);
            }

            messageContext.Entry(message).State = EntityState.Modified;
            await messageContext.SaveChangesAsync(cancellationToken);
        }
    }
}