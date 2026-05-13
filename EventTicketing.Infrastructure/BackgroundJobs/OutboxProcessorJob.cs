using System.Data;
using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class OutboxProcessorJob
{
    private const int BatchSize = 100;
    private const int RecoveryTimeoutMinutes = 5;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxProcessorJob> _logger;

    public OutboxProcessorJob(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<OutboxProcessorJob> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessAsync(CancellationToken ct = default)
    {
        // 1. Восстановление зависших сообщений
        await RecoverStaleMessagesAsync(ct);

        // 2. Атомарный захват батча
        var claimed = await ClaimBatchAsync(ct);
        if (claimed.Count == 0) return;

        // 3. Обработка каждого сообщения
        foreach (var dto in claimed)
        {
            await ProcessSingleMessageAsync(dto, ct);
        }
    }

    private async Task RecoverStaleMessagesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var sql = $@"
        UPDATE public.""OutboxMessages""
        SET ""Status"" = '{OutboxStatus.Pending}', ""ProcessingStartedAt"" = NULL
        WHERE ""Status"" = '{OutboxStatus.Processing}' 
          AND ""ProcessingStartedAt"" < NOW() - INTERVAL '{RecoveryTimeoutMinutes} minutes'";

        var affected = await context.Database.ExecuteSqlRawAsync(sql, ct);
        if (affected > 0)
            _logger.LogInformation("Recovered {Count} stale outbox messages", affected);
    }

    private async Task<List<OutboxMessageDto>> ClaimBatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var sql = $@"
        UPDATE public.""OutboxMessages""
        SET ""Status"" = '{OutboxStatus.Processing}', ""ProcessingStartedAt"" = NOW()
        WHERE ""Id"" IN (
            SELECT ""Id"" FROM public.""OutboxMessages""
            WHERE ""Status"" = '{OutboxStatus.Pending}' AND ""RetryCount"" < 3
            ORDER BY ""CreatedAt""
            LIMIT {BatchSize}
            FOR UPDATE SKIP LOCKED
        )
        RETURNING ""Id"", ""Type"", ""Data""";

        return await context.Database
            .SqlQueryRaw<OutboxMessageDto>(sql)
            .ToListAsync(ct);
    }

    private async Task ProcessSingleMessageAsync(OutboxMessageDto dto, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var message = await context.OutboxMessages
            .FirstOrDefaultAsync(m => m.Id == dto.Id, ct);

        if (message is null) return;

        // Проверка Inbox (до перехода на составной ключ в Task 2.3 — текущая логика)
        bool alreadyProcessed = await context.InboxMessages
            .AnyAsync(m => m.Id == message.Id, ct);

        if (alreadyProcessed)
        {
            message.MarkAsProcessed(_timeProvider);
            await context.SaveChangesAsync(ct);
            return;
        }

        await using var tx = await context.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        try
        {
            var domainEvent = EventTypeRegistry.Deserialize(message.Type, message.Data);
            await mediator.Publish(domainEvent, ct);

            context.InboxMessages.Add(new InboxMessage(
                message.Id, message.Type, _timeProvider.GetUtcNow().UtcDateTime));

            message.MarkAsProcessed(_timeProvider);
            await context.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Outbox message {Id} processed", message.Id);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(ct);
            _logger.LogError(ex, "Outbox message {Id} failed", message.Id);

            // Запись ошибки в отдельном scope (чистый контекст)
            await SaveFailureAsync(dto.Id, ex.ToString(), ct);
        }
    }

    private async Task SaveFailureAsync(Guid messageId, string error, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var message = await context.OutboxMessages
            .FirstOrDefaultAsync(m => m.Id == messageId, ct);

        if (message is not null)
        {
            message.MarkAsFailed(error);
            await context.SaveChangesAsync(ct);
        }
    }

    private record OutboxMessageDto(Guid Id, string Type, string Data);
}