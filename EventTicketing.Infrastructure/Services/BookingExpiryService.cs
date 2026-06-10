using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Services;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace EventTicketing.Infrastructure.Services;

/// <summary>
/// Processes expired bookings in micro-batches, releasing inventory and raising
/// <see cref="Domain.Events.BookingExpiredEvent"/>.
/// </summary>
public class BookingExpiryService : IBookingExpiryService
{
    private const int MicroBatchSize = 10;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;

    /// <summary>
    /// Initializes a new instance with required dependencies.
    /// </summary>
    public BookingExpiryService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<BookingExpiryService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        int totalProcessed = 0;
        bool hasMore = true;

        // Single scope and DbContext for the entire cycle to avoid connection churn.
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cancellationService = scope.ServiceProvider.GetRequiredService<IBookingCancellationService>();

        while (hasMore && !ct.IsCancellationRequested)
        {
            var now = _timeProvider.GetUtcNow();

            await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                string statusParam = BookingStatus.Pending.ToString();

                var expiredBookingIds = await context.Database
                    .SqlQuery<Guid>($@"
                    SELECT ""Id""
                    FROM ""Bookings""
                    WHERE ""Status"" = {statusParam} AND ""ExpiresAt"" < {now}
                    ORDER BY ""ExpiresAt""
                    LIMIT {MicroBatchSize}
                    FOR UPDATE SKIP LOCKED")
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
                    "PostgreSQL lock conflict ({SqlState}) during micro-batch. Aborting current execution chain.",
                    sqlState);
                break;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Concurrency conflict during micro-batch save. Aborting current execution chain.");
                break;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogError(ex, "Critical error while processing expired bookings.");
                throw;
            }
            finally
            {
                // Prevent memory bloat in long-lived DbContext.
                context.ChangeTracker.Clear();
            }
        }

        if (totalProcessed > 0)
            _logger.LogInformation("Expired bookings processed: {Count}", totalProcessed);
    }

    /// <summary>
    /// Detects deadlock (40P01) and lock-not-available (55P03) exceptions from PostgreSQL.
    /// The latter is relevant when using advisory locks or <c>SKIP LOCKED</c> with contentious resources.
    /// </summary>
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