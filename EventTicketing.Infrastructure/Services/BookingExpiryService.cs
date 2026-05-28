// EventTicketing.Infrastructure/Services/BookingExpiryService.cs
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Services;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace EventTicketing.Infrastructure.Services;

public class BookingExpiryService : IBookingExpiryService
{
    private const int BatchSize = 100;
    private const int MaxRetries = 3;

    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;
    private readonly BookingCancellationService _cancellationService;

    public BookingExpiryService(
        AppDbContext context,
        TimeProvider timeProvider,
        ILogger<BookingExpiryService> logger,
        BookingCancellationService cancellationService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cancellationService = cancellationService ?? throw new ArgumentNullException(nameof(cancellationService));
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        int totalProcessed = 0;
        bool hasMore = true;

        while (hasMore)
        {
            var now = _timeProvider.GetUtcNow();
            int retry = 0;
            bool processed = false;

            while (!processed && retry < MaxRetries)
            {
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

                try
                {
                    var ids = await _context.Database
                        .SqlQueryRaw<Guid>(
                            $@"
                            SELECT b.""Id""
                            FROM public.""Bookings"" b
                            WHERE b.""Status"" = 'Pending' AND b.""ExpiresAt"" < @now
                            ORDER BY b.""ExpiresAt""
                            LIMIT {BatchSize}
                            FOR UPDATE SKIP LOCKED",
                            new NpgsqlParameter("now", now))
                        .ToListAsync(ct);

                    if (ids.Count == 0)
                    {
                        await tx.RollbackAsync(ct);
                        hasMore = false;
                        processed = true;
                        break;
                    }

                    hasMore = ids.Count == BatchSize;

                    var bookings = await _context.Bookings
                        .Where(b => ids.Contains(b.Id))
                        .Include(b => b.Items)
                            .ThenInclude(i => i.TicketType)
                        .ToListAsync(ct);

                    foreach (var booking in bookings)
                    {
                        _cancellationService.ExpireBooking(booking, now); // ВЫЗЫВАЕМ ПРАВИЛЬНЫЙ МЕТОД
                    }

                    await _context.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);

                    totalProcessed += bookings.Count;
                    processed = true;

                    _context.ChangeTracker.Clear();
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    await tx.RollbackAsync(ct);
                    retry++;

                    _logger.LogWarning(ex,
                        "Concurrency conflict during expiry processing (attempt {Retry}/{MaxRetries})",
                        retry, MaxRetries);

                    _context.ChangeTracker.Clear();

                    if (retry >= MaxRetries)
                    {
                        _logger.LogError(ex, "Max retries exceeded for batch expiry. Some bookings may remain expired.");
                        throw;
                    }

                    await Task.Delay(TimeSpan.FromMilliseconds(100 * retry), ct);
                }
            }
        }

        if (totalProcessed > 0)
        {
            _logger.LogInformation("Expired bookings processed: {Count}", totalProcessed);
        }
    }
}