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
    private const int BatchSize = 100;
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;

    public BookingExpiryService(AppDbContext context, TimeProvider timeProvider, ILogger<BookingExpiryService> logger)
    {
        _context = context;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();
        int totalProcessed = 0;

        while (true)
        {
            // 1. Загружаем батч просроченных броней
            var batch = await _context.Bookings
                .Where(b => b.Status == BookingStatus.Pending && b.ExpiresAt < now)
                .Include(b => b.Items)
                .OrderBy(b => b.ExpiresAt)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0) break;

            // 2. Единый запрос на все TicketType
            var allTypeIds = batch.SelectMany(b => b.Items.Select(i => i.TicketTypeId)).Distinct().ToList();
            var ticketTypes = await _context.TicketTypes
                .Where(tt => allTypeIds.Contains(tt.Id))
                .ToDictionaryAsync(tt => tt.Id, ct);

            // 3. Обработка в памяти
            foreach (var booking in batch)
            {
                var bookingEventIds = new HashSet<Guid>();
                foreach (var item in booking.Items)
                {
                    var tt = ticketTypes[item.TicketTypeId];
                    tt.Release(item.Quantity);
                    bookingEventIds.Add(tt.EventId);
                }
                booking.Expire(now, bookingEventIds);
            }

            // 4. Сохранение с обработкой конфликтов
            await SaveBatchWithConcurrencyRetryAsync(ct);
            _context.ChangeTracker.Clear();
            totalProcessed += batch.Count;
        }

        _logger.LogInformation("Expired bookings processed: {Count}", totalProcessed);
    }

    private async Task SaveBatchWithConcurrencyRetryAsync(CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Отсоединяем конфликтующие записи и повторяем сохранение
            foreach (var entry in ex.Entries)
            {
                entry.State = EntityState.Detached;
            }
            _logger.LogWarning("Skipped {Count} bookings due to concurrency conflict", ex.Entries.Count);

            // Пробуем ещё раз
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException secondEx)
            {
                foreach (var entry in secondEx.Entries)
                {
                    entry.State = EntityState.Detached;
                }
                _logger.LogWarning("Skipped {Count} additional bookings due to concurrency conflict", secondEx.Entries.Count);
                // Третья попытка (опционально)
                await _context.SaveChangesAsync(ct);
            }
        }
    }
}