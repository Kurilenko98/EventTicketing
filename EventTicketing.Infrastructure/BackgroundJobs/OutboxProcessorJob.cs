using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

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
                // Пока заглушка: просто логируем, что обработали.
                _logger.LogInformation("Processing outbox message {MessageId} of type {Type}", message.Id, message.Type);
                // В будущем здесь будет диспатч события в зависимости от Type.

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