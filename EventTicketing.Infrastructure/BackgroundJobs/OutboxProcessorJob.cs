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
            .Where(m => m.ProcessedAt == null && m.RetryCount < 3)
            .OrderBy(m => m.CreatedAt)
            .Take(100)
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
                object domainEvent;
                try
                {
                    domainEvent = EventTypeRegistry.Deserialize(message.Type, message.Data);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Failed to deserialize Outbox message {MessageId} type {Type}. Payload (truncated): {Payload}",
                        message.Id,
                        message.Type,
                        message.Data.Length > 500 ? message.Data.Substring(0, 500) : message.Data);
                    message.MarkAsFailed($"Deserialization error: {ex.Message}");
                    messageContext.Entry(message).Property(nameof(message.Error)).IsModified = true;
                    messageContext.Entry(message).Property(nameof(message.RetryCount)).IsModified = true;
                    await messageContext.SaveChangesAsync(cancellationToken);
                    continue;
                }

                await mediator.Publish(domainEvent, cancellationToken);
                message.MarkAsProcessed(_timeProvider);
                _logger.LogInformation("Processed outbox message {MessageId}", message.Id);
            }
            catch (Exception ex)
            {
                message.MarkAsFailed(ex.Message);
                _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);
            }

            messageContext.Entry(message).State = EntityState.Modified;
            await messageContext.SaveChangesAsync(cancellationToken);
        }
    }
}