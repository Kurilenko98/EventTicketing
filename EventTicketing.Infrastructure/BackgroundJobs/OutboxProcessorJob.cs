using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Text.Json;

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
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            var messages = await context.OutboxMessages
                .FromSqlRaw(@"
                    SELECT * FROM public.""OutboxMessages""
                    WHERE ""ProcessedAt"" IS NULL AND ""RetryCount"" < 3
                    ORDER BY ""CreatedAt""
                    LIMIT 100
                    FOR UPDATE SKIP LOCKED")
                .ToListAsync(cancellationToken);

            if (messages.Count == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return;
            }

            foreach (var message in messages)
            {
                try
                {
                    var eventType = Type.GetType(message.Type);
                    if (eventType == null)
                    {
                        _logger.LogError("Could not resolve type: {Type}", message.Type);
                        message.MarkAsFailed($"Unknown event type: {message.Type}");
                        continue;
                    }

                    var domainEvent = JsonSerializer.Deserialize(message.Data, eventType);
                    if (domainEvent == null)
                    {
                        throw new InvalidOperationException($"Failed to deserialize event {message.Id}");
                    }

                    // Публикация через MediatR (событие должно реализовывать INotification)
                    await mediator.Publish(domainEvent, cancellationToken);

                    message.MarkAsProcessed(_timeProvider);
                    _logger.LogInformation("Processed outbox message {MessageId}", message.Id);
                }
                catch (Exception ex)
                {
                    message.MarkAsFailed(ex.Message);
                    _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Fatal error during outbox processing");
            throw;
        }
    }
}