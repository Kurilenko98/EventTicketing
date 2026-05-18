using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class BackgroundJobTests : IntegrationTestBase
{
    public BackgroundJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    private async Task<Guid> CreateEventAndTicketType(int totalQuantity)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ev = new EventBuilder(TimeProvider)
            .WithTicketType(tt => tt.WithQuantity(totalQuantity))
            .Build();
        db.Events.Add(ev);
        await db.SaveChangesAsync();
        return ev.TicketTypes.First().Id;
    }

    [Fact]
    public async Task ExpiredBooking_ConcurrentModification_ShouldRetryAndSucceed()
    {
        var ticketTypeId = await CreateEventAndTicketType(10);
        var userId = Guid.NewGuid();

        var bookingId = await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(2);
            var booking = new BookingBuilder(TimeProvider.GetUtcNow())
                .WithUserId(userId)
                .AddItem(ticketTypeId, 2)
                .Build();
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            return booking.Id;
        });

        // Сдвигаем время на 15 минут вперед
        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Симулируем конкурентную модификацию другого процесса
        await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(1);
            await db.SaveChangesAsync();
        });

        // Вызываем сервис истечения – он должен корректно обработать, даже с конкурирующими изменениями (CTE атомарно)
        await ProcessExpiredBookingsAsync();

        await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            // Изначально 10, зарезервировано 2, потом ещё 1 = осталось 7.
            // После истечения брони на 2 билета возвращаются, остаётся 9.
            tt!.Remaining.Should().Be(9);
            var booking = await db.Bookings.FindAsync(bookingId);
            booking!.Status.Should().Be(BookingStatus.Expired);
        });

    }
    [Fact]
    public async Task ExpiredBooking_GeneratesBookingExpiredEventInOutbox()
    {
        // Arrange: создаём истёкшую бронь
        var ticketTypeId = await CreateEventAndTicketType(5);
        var bookingId = await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(1);
            var booking = new BookingBuilder(TimeProvider.GetUtcNow())
                .WithUserId(Guid.NewGuid())
                .AddItem(ticketTypeId, 1)
                .Build();
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            return booking.Id;
        });

        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Act
        await ProcessExpiredBookingsAsync();
        await ProcessOutboxMessagesAsync(); // чтобы событие обработалось

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var outboxMsg = await db.OutboxMessages
                .FirstOrDefaultAsync(m => m.Type == "BookingExpired");
            outboxMsg.Should().NotBeNull();
        });
    }
}