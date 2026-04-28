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

                // ШАГ 1: Получаем только ID просроченных броней с блокировкой.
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

                // ШАГ 2: Загружаем сущности через LINQ с корректной инициализацией полей.
                var bookings = await context.Bookings
                    .Include(b => b.Items)
                    .Where(b => expiredBookingIds.Contains(b.Id))
                    .ToListAsync(ct);

                var ticketTypeIds = bookings
                    .SelectMany(b => b.Items.Select(i => i.TicketTypeId))
                    .Distinct()
                    .ToArray();

                // ШАГ 3: Пессимистическая блокировка TicketTypes.
                await context.Database.ExecuteSqlRawAsync(
                    @"SELECT 1 FROM public.""TicketTypes"" WHERE ""Id"" = ANY({0}) FOR UPDATE",
                    new object[] { ticketTypeIds });

                // ШАГ 4: Загружаем актуальные TicketTypes через LINQ.
                var ticketTypes = await context.TicketTypes
                    .Where(tt => ticketTypeIds.Contains(tt.Id))
                    .ToDictionaryAsync(tt => tt.Id, ct);

                // Обработка
                foreach (var booking in bookings)
                {
                    foreach (var item in booking.Items)
                    {
                        if (ticketTypes.TryGetValue(item.TicketTypeId, out var tt))
                        {
                            item.TicketType = tt;
                        }
                    }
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