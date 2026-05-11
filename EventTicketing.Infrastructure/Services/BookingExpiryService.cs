using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Services;

public class BookingExpiryService : IBookingExpiryService
{
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;

    public BookingExpiryService(
        AppDbContext context,
        ICacheService cacheService,
        TimeProvider timeProvider,
        ILogger<BookingExpiryService> logger)
    {
        _context = context;
        _cacheService = cacheService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();

        var sql = @"
            WITH Expired_Bookings AS (
                UPDATE ""Bookings""
                SET ""Status"" = @expiredStatus
                WHERE ""Status"" = @pendingStatus AND ""ExpiresAt"" < @now
                RETURNING ""Id""
            ),
            Updated_Tickets AS (
                UPDATE ""TicketTypes"" tt
                SET ""Remaining"" = tt.""Remaining"" + bi.""Quantity""
                FROM ""BookingItems"" bi
                INNER JOIN Expired_Bookings eb ON bi.""BookingId"" = eb.""Id""
                WHERE bi.""TicketTypeId"" = tt.""Id""
                RETURNING tt.""EventId""
            )
            SELECT DISTINCT ""EventId"" FROM Updated_Tickets;";

        var affectedEventIds = await _context.Database
    .SqlQueryRaw<Guid>(sql,
        new NpgsqlParameter("expiredStatus", NpgsqlDbType.Text) { Value = BookingStatus.Expired.ToString() },
        new NpgsqlParameter("pendingStatus", NpgsqlDbType.Text) { Value = BookingStatus.Pending.ToString() },
        new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now })
    .ToListAsync(ct);

        if (affectedEventIds.Count == 0) return;

        foreach (var eventId in affectedEventIds)
            await _cacheService.InvalidateTagAsync($"events:{eventId}", ct);

        await _cacheService.InvalidateTagAsync(CacheConstants.EventsListTag, ct);
        _logger.LogInformation("Expired bookings processed. Released seats for {EventCount} events.", affectedEventIds.Count);
    }
}