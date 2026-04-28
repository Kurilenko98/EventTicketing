using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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
        const int batchSize = 100;
        bool hasMore;

        do
        {
            hasMore = false;

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var expiredIds = await GetExpiredBookingIdsAsync(context, batchSize, ct);
            if (expiredIds.Count == 0) return;

            hasMore = expiredIds.Count == batchSize;

            var bookings = await context.Bookings
                .Include(b => b.Items).ThenInclude(i => i.TicketType)
                .Where(b => expiredIds.Contains(b.Id))
                .ToListAsync(ct);

            foreach (var booking in bookings)
            {
                try
                {
                    booking.Expire();
                }
                catch (InvalidOperationException ex)
                {
                    _logger.LogError(ex, "Invalid operation while expiring booking {Id}. Skipping.", booking.Id);
                    context.Entry(booking).State = EntityState.Unchanged;
                }
                catch (ArgumentException ex)
                {
                    _logger.LogError(ex, "Invalid argument while expiring booking {Id}. Skipping.", booking.Id);
                    context.Entry(booking).State = EntityState.Unchanged;
                }
            }

            await context.SaveChangesAsync(ct);
            _logger.LogInformation("Successfully expired {Count} bookings.", bookings.Count);

        } while (hasMore && !ct.IsCancellationRequested);
    }

    private async Task<List<Guid>> GetExpiredBookingIdsAsync(AppDbContext context, int take, CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();
        return await context.Bookings
            .Where(b => b.Status == Domain.Enums.BookingStatus.Pending
                        && b.ExpiresAt < now)
            .OrderBy(b => b.ExpiresAt)
            .Take(take)
            .Select(b => b.Id)
            .ToListAsync(ct);
    }
}