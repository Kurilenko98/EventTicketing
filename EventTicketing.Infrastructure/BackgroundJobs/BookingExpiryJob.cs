using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Text.Json;
using Npgsql;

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

        while (!ct.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            await using var connection = context.Database.GetDbConnection();
            await connection.OpenAsync(ct);

            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // 1. Атомарно обновляем просроченные брони и получаем детали для Outbox
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"
                WITH expired AS (
                    SELECT b.""Id"" AS booking_id, bi.""TicketTypeId"" AS ticket_type_id, bi.""Quantity"" AS quantity
                    FROM public.""Bookings"" b
                    INNER JOIN public.""BookingItems"" bi ON bi.""BookingId"" = b.""Id""
                    WHERE b.""Status"" = 'Pending' AND b.""ExpiresAt"" < @now
                    ORDER BY b.""ExpiresAt""
                    LIMIT @batchSize
                    FOR UPDATE OF b SKIP LOCKED
                ),
                update_bookings AS (
                    UPDATE public.""Bookings"" SET ""Status"" = 'Expired'
                    FROM expired e
                    WHERE ""Bookings"".""Id"" = e.booking_id
                )
                SELECT e.booking_id, e.ticket_type_id, e.quantity, tt.""EventId"" AS event_id
                FROM expired e
                INNER JOIN public.""TicketTypes"" tt ON tt.""Id"" = e.ticket_type_id;";

            command.Parameters.Add(new NpgsqlParameter("now", _timeProvider.GetUtcNow()));
            command.Parameters.Add(new NpgsqlParameter("batchSize", batchSize));

            // Материализуем данные сразу, закрывая ридер в явном блоке
            List<(Guid BookingId, Guid TicketTypeId, int Quantity, Guid EventId)> expiredData;
            await using (var reader = await command.ExecuteReaderAsync(ct))
            {
                expiredData = new List<(Guid, Guid, int, Guid)>();
                while (await reader.ReadAsync(ct))
                {
                    expiredData.Add((
                        reader.GetGuid(0),
                        reader.GetGuid(1),
                        reader.GetInt32(2),
                        reader.GetGuid(3)
                    ));
                }
            } // reader closed here

            if (expiredData.Count == 0)
            {
                await transaction.CommitAsync(ct);
                break;
            }

            // 2. Группируем по бронированию для генерации Outbox-сообщений
            var bookingGroups = expiredData
                .GroupBy(d => d.BookingId)
                .Select(g => new
                {
                    BookingId = g.Key,
                    Items = g.Select(i => new { i.TicketTypeId, i.Quantity }).ToList()
                })
                .ToList();

            var outboxMessages = new List<OutboxMessage>();
            foreach (var booking in bookingGroups)
            {
                var evt = new BookingExpiredEvent(
                    booking.BookingId,
                    booking.Items.Select(i => new BookingItemInfo(i.TicketTypeId, i.Quantity))
                );
                var serialized = JsonSerializer.Serialize(evt);
                outboxMessages.Add(new OutboxMessage(
                                       EventTypeRegistry.GetKey(typeof(BookingExpiredEvent)),
                                       serialized,
                                 _timeProvider)
);
            }

            await context.OutboxMessages.AddRangeAsync(outboxMessages, ct);
            await context.SaveChangesAsync(ct);   // batch-вставка

            await transaction.CommitAsync(ct);

            // 3. Инвалидация кэша для затронутых мероприятий (вне транзакции)
            var eventIds = expiredData.Select(d => d.EventId).Distinct();
            foreach (var eventId in eventIds)
            {
                await mediator.Publish(new EventCapacityChangedEvent(eventId), ct);
            }

            _logger.LogInformation("Processed batch of {Count} expired bookings", bookingGroups.Count);
        }
    }
}