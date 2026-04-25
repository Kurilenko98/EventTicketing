using EventTicketing.Application.Common.Resilience;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;

namespace EventTicketing.Infrastructure.BackgroundJobs
{
    public class BookingExpiryJob
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<BookingExpiryJob> _logger;
        private readonly IAsyncPolicy _retryPolicy;
        private readonly TimeProvider _timeProvider;

        public BookingExpiryJob(
            IServiceScopeFactory scopeFactory,
            ILogger<BookingExpiryJob> logger,
            TimeProvider timeProvider)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _retryPolicy = Policies.RetryOnConcurrency;
            _timeProvider = timeProvider;
        }

        public async Task ProcessExpiredBookingsAsync()
        {
            const int batchSize = 100;
            bool hasMore;

            do
            {
                // 1. Получаем только Id просроченных броней (без Include)
                List<Guid> expiredIds;
                using (var scope = _scopeFactory.CreateScope())
                {
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    expiredIds = await context.Bookings
                        .Where(b => b.Status == Domain.Enums.BookingStatus.Pending
                                    && b.ExpiresAt < _timeProvider.GetUtcNow().UtcDateTime)
                        .OrderBy(b => b.ExpiresAt)
                        .Take(batchSize)
                        .Select(b => b.Id)
                        .ToListAsync();
                }

                hasMore = expiredIds.Count == batchSize;

                if (!expiredIds.Any() && !hasMore)
                    break;

                foreach (var bookingId in expiredIds)
                {
                    try
                    {
                        await _retryPolicy.ExecuteAsync(async () =>
                        {
                            // 2. При каждой попытке создаём новый scope и загружаем бронь заново
                            using (var innerScope = _scopeFactory.CreateScope())
                            {
                                var innerContext = innerScope.ServiceProvider.GetRequiredService<AppDbContext>();
                                var booking = await innerContext.Bookings
                                    .Include(b => b.Items)
                                        .ThenInclude(i => i.TicketType)
                                    .FirstOrDefaultAsync(b => b.Id == bookingId);

                                if (booking == null)
                                {
                                    _logger.LogWarning("Booking {BookingId} not found during expiry processing", bookingId);
                                    return;
                                }

                                booking.Expire(_timeProvider);

                                foreach (var item in booking.Items)
                                {
                                    innerContext.Entry(item.TicketType).State = EntityState.Modified;
                                }

                                await innerContext.SaveChangesAsync();
                            }
                        });

                        _logger.LogInformation("Expired booking {BookingId} processed.", bookingId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to expire booking {BookingId} after retries", bookingId);
                    }
                }
            } while (hasMore);
        }
    }
}