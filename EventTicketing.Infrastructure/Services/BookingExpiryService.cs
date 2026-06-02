using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Services;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace EventTicketing.Infrastructure.Services;

public class BookingExpiryService : IBookingExpiryService
{
    private const int MicroBatchSize = 10;
    private const int MaxRetries = 3;
    private const int RetryDelayMs = 100;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;

    public BookingExpiryService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<BookingExpiryService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        int totalProcessed = 0;
        bool hasMore = true;

        while (hasMore && !ct.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cancellationService = scope.ServiceProvider.GetRequiredService<IBookingCancellationService>();

            var now = _timeProvider.GetUtcNow();

            await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                var expiredBookingIds = await context.Database
                    .SqlQueryRaw<Guid>(
                        $@"
                        SELECT b.""Id""
                        FROM public.""Bookings"" b
                        WHERE b.""Status"" = 'Pending' AND b.""ExpiresAt"" < @now
                        ORDER BY b.""ExpiresAt""
                        LIMIT {MicroBatchSize}
                        FOR UPDATE SKIP LOCKED",
                        new NpgsqlParameter("now", now))
                    .ToListAsync(ct);

                if (expiredBookingIds.Count == 0)
                {
                    hasMore = false;
                    await tx.CommitAsync(ct);
                    break;
                }

                hasMore = expiredBookingIds.Count == MicroBatchSize;

                var bookings = await context.Bookings
                    .Where(b => expiredBookingIds.Contains(b.Id))
                    .Include(b => b.Items)
                        .ThenInclude(i => i.TicketType)
                    .ToListAsync(ct);

                foreach (var booking in bookings)
                {
                    cancellationService.ExpireBooking(booking, now);
                    totalProcessed++;
                }

                await context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex) when (IsDeadlockOrLockException(ex, out var sqlState))
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex,
                    "PostgreSQL lock conflict ({SqlState}) during micro-batch. Retrying next cycle.",
                    sqlState);
                await Task.Delay(RetryDelayMs, ct);
                break;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Concurrency conflict during micro-batch save. Retrying next cycle.");
                break;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogError(ex, "Critical error while processing expired bookings.");
                throw;
            }
        }

        if (totalProcessed > 0)
            _logger.LogInformation("Expired bookings processed: {Count}", totalProcessed);
    }

    private static bool IsDeadlockOrLockException(Exception ex, out string? sqlState)
    {
        sqlState = null;
        var postgresEx = ex as PostgresException ?? (ex as DbUpdateException)?.InnerException as PostgresException;

        if (postgresEx != null && (postgresEx.SqlState == "40P01" || postgresEx.SqlState == "55P03"))
        {
            sqlState = postgresEx.SqlState;
            return true;
        }

        return false;
    }
}