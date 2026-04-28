using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection; // Для Scope
using System.Data;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class OutboxProcessorJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessorJob> _logger;

    public OutboxProcessorJob(IServiceScopeFactory scopeFactory, ILogger<OutboxProcessorJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ProcessAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // Используем FromSql для захвата строк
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
                // Нет работы — мгновенный выход без транзакционных затрат
                await transaction.RollbackAsync(cancellationToken);
                return;
            }

            foreach (var message in messages)
            {
                try
                {
                    // Логика диспетчеризации (MediatR/Bus)
                    message.MarkAsProcessed();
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
            _logger.LogCritical(ex, "Fatal error during outbox processing. Rolling back.");
            // transaction.RollbackAsync() вызовется автоматически при Dispose, если Commit не был вызван
            throw;
        }
    }
}