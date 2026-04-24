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
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<BookingExpiryJob> _logger;
        private readonly IAsyncPolicy _retryPolicy;
        private readonly TimeProvider _timeProvider;

        public BookingExpiryJob(IServiceProvider serviceProvider, ILogger<BookingExpiryJob> logger, TimeProvider timeProvider)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _retryPolicy = Policies.RetryOnConcurrency;
            _timeProvider = timeProvider;
        }

        public async Task ProcessExpiredBookingsAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            const int batchSize = 100;
            bool hasMore;

            do
            {
                var expiredBookings = await context.Bookings
                    .Include(b => b.Items)
                        .ThenInclude(i => i.TicketType)
                    .Where(b => b.Status == Domain.Enums.BookingStatus.Pending && b.ExpiresAt < _timeProvider.GetUtcNow())
                    .Take(batchSize)
                    .ToListAsync();

                hasMore = expiredBookings.Count == batchSize;

                if (!expiredBookings.Any() && !hasMore)
                {
                    _logger.LogInformation("No expired bookings found.");
                    break;
                }

                foreach (var booking in expiredBookings)
                {
                    try
                    {
                        await _retryPolicy.ExecuteAsync(async () =>
                        {
                            booking.Expire(_timeProvider);

                            foreach (var item in booking.Items)
                            {
                                context.Entry(item.TicketType).State = EntityState.Modified;
                            }

                            await context.SaveChangesAsync();
                        });

                        _logger.LogInformation("Expired booking {BookingId} processed.", booking.Id);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to expire booking {BookingId} after retries", booking.Id);
                    }
                }
            } while (hasMore);
        }
    }
}