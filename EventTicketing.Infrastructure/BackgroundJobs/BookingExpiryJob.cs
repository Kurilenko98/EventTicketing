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
                var nowUtc = _timeProvider.GetUtcNow();

                var bookings = await context.Bookings
                    .FromSqlRaw(@"
                        SELECT * FROM public.""Bookings""
                        WHERE ""Status"" = 'Pending' AND ""ExpiresAt"" < {0}
                        ORDER BY ""ExpiresAt""
                        LIMIT {1}
                        FOR UPDATE SKIP LOCKED", nowUtc.UtcDateTime, batchSize)
                    .Include(b => b.Items)
                        .ThenInclude(i => i.TicketType)
                    .ToListAsync(ct);

                if (bookings.Count == 0) break;

                foreach (var booking in bookings)
                {
                    var savepointName = $"Booking_{booking.Id:N}";
                    await transaction.CreateSavepointAsync(savepointName, ct);

                    try
                    {
                        booking.Expire();
                        await context.SaveChangesAsync(ct);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or DbUpdateException)
                    {
                        _logger.LogWarning(ex, "Failed to expire booking {BookingId}. Rolling back to savepoint.", booking.Id);

                        await transaction.RollbackToSavepointAsync(savepointName, ct);

                        // Оптимизированная перезагрузка разделяемых сущностей
                        var uniqueTicketTypes = booking.Items
                            .Select(i => i.TicketType)
                            .Where(tt => tt != null)
                            .Distinct();

                        foreach (var tt in uniqueTicketTypes)
                        {
                            await context.Entry(tt!).ReloadAsync(ct);
                        }

                        // Открепление графа упавшей брони
                        context.Entry(booking).State = EntityState.Detached;
                        foreach (var item in booking.Items)
                        {
                            context.Entry(item).State = EntityState.Detached;
                        }
                    }
                }

                await transaction.CommitAsync(ct);
                _logger.LogInformation("Processed batch of {Count} expired bookings.", bookings.Count);
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Fatal failure in batch processing.");
                break;
            }
        }
    }
}