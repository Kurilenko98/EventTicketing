using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Data;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class BookingExpiryJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingExpiryJob> _logger;
    private readonly TimeProvider _timeProvider;

    public BookingExpiryJob(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingExpiryJob> logger,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct = default)
    {
        const int batchSize = 20;

        while (!ct.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await using var transaction = await context.Database
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            try
            {
                var nowOffset = _timeProvider.GetUtcNow();

                // Шаг 1: Получаем просроченные брони с пессимистической блокировкой
                var expiredBookingIds = await context.Bookings
                    .FromSqlRaw(@"
                        SELECT ""Id"" FROM public.""Bookings""
                        WHERE ""Status"" = {0} AND ""ExpiresAt"" < {1}
                        ORDER BY ""ExpiresAt""
                        LIMIT {2}
                        FOR UPDATE SKIP LOCKED",
                        BookingStatus.Pending.ToString(),
                        nowOffset,
                        batchSize)
                    .Select(b => b.Id)
                    .ToListAsync(ct);

                if (expiredBookingIds.Count == 0)
                    break;

                // Шаг 2: Загружаем брони с элементами (TicketType больше не нужен)
                var bookings = await context.Bookings
                    .Include(b => b.Items)
                    .Where(b => expiredBookingIds.Contains(b.Id))
                    .ToListAsync(ct);

                // Шаг 3: Вызываем Expire для каждой брони (генерирует событие, не трогает остатки)
                foreach (var booking in bookings)
                {
                    booking.Expire();
                }

                await context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                _logger.LogInformation("Processed batch of {Count} expired bookings", bookings.Count);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogInformation("Concurrency conflict in batch. Retrying...");
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Fatal error in BookingExpiryJob. Stopping.");
                break;
            }
        }
    }
}