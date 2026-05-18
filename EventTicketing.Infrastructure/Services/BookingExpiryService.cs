using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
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

    public BookingExpiryService(AppDbContext context, TimeProvider timeProvider, ILogger<BookingExpiryService> logger)
    {
        _context = context;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        int totalProcessed = 0;
        bool hasMore = true;

        while (hasMore)
        {
            // Обновляем время для каждого батча
            var now = _timeProvider.GetUtcNow();
            int retry = 0;
            bool processed = false;

            while (!processed && retry < MaxRetries)
            {
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

                try
                {
                    // 1. Атомарно захватываем ID просроченных броней с пессимистической блокировкой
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

                    // 2. Загружаем сущности в той же транзакции
                    var bookings = await _context.Bookings
                        .Where(b => ids.Contains(b.Id))
                        .Include(b => b.Items)
                            .ThenInclude(i => i.TicketType)
                        .ToListAsync(ct);

                    // 3. Доменные операции
                    foreach (var booking in bookings)
                    {
                        var affectedEventIds = new HashSet<Guid>();

                        foreach (var item in booking.Items)
                        {
                            var ticketType = item.TicketType;
                            if (ticketType != null)
                            {
                                ticketType.Release(item.Quantity);
                                affectedEventIds.Add(ticketType.EventId);
                            }
                        }

                        booking.Expire(now, affectedEventIds);
                    }

                    // 4. Сохраняем (доменные события автоматически попадают в Outbox)
                    await _context.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);

                    totalProcessed += bookings.Count;
                    processed = true;

                    // КРИТИЧНО: Очищаем ChangeTracker после успешного коммита, чтобы избежать утечки памяти
                    _context.ChangeTracker.Clear();
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    await tx.RollbackAsync(ct);
                    retry++;

                    _logger.LogWarning(ex,
                        "Concurrency conflict during expiry processing (attempt {Retry}/{MaxRetries})",
                        retry, MaxRetries);

                    // Очищаем трекер для чистого состояния перед следующей попыткой
                    _context.ChangeTracker.Clear();

                    if (retry >= MaxRetries)
                    {
                        _logger.LogError(ex, "Max retries exceeded for batch expiry. Some bookings may remain expired.");
                        throw;
                    }

                    // Экспоненциальная задержка перед повторной попыткой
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