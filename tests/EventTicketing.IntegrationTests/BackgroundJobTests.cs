using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using FluentAssertions;
using MediatR;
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
        var now = TimeProvider.GetUtcNow().UtcDateTime;

        // Arrange: создать бронь, зарезервировать билеты
        var bookingId = await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(2);
            var booking = new BookingBuilder(TimeProvider)
                .WithUserId(userId)
                .AddItem(ticketTypeId, 2)
                .Build();
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            return booking.Id;
        });
        // Сдвигаем время для истечения
        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Эмулируем конкурентное изменение
        await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(1);
            await db.SaveChangesAsync();
        });

        // Act: отправляем команду истечения
        using var scope = Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(new ExpireBookingCommand(bookingId));

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.Remaining.Should().Be(9); // было 10, зарезерв. 2+1, вернули 2 → 9
            var booking = await db.Bookings.FindAsync(bookingId);
            booking!.Status.Should().Be(BookingStatus.Expired);
        });
    }
}