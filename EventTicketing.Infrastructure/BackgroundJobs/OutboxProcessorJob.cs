using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Фоновая задача для обработки исходящих сообщений (Outbox Pattern).
/// В текущей реализации является заглушкой: сообщения помечаются как обработанные без реальной диспетчеризации.
/// Полноценная реализация (публикация событий через MediatR, отправка email, генерация PDF) планируется в будущих итерациях.
/// </summary>
public class OutboxProcessorJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<OutboxProcessorJob> _logger;

    public OutboxProcessorJob(AppDbContext context, ILogger<OutboxProcessorJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task ProcessAsync(CancellationToken cancellationToken = default)
    {
        var messages = await _context.OutboxMessages
            .Where(m => m.ProcessedAt == null && m.RetryCount < 3)
            .OrderBy(m => m.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                // ЗАГЛУШКА: реальная диспетчеризация событий будет добавлена позже
                _logger.LogInformation("Processing outbox message {MessageId} of type {Type} (placeholder)", message.Id, message.Type);

                // TODO: Implement actual event dispatch (e.g., via MediatR, email service, PDF generation)

                message.MarkAsProcessed();
            }
            catch (Exception ex)
            {
                message.MarkAsFailed(ex.Message);
                _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}