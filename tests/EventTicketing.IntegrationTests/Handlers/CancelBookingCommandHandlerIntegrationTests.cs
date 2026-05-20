using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.TestServices;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests.Handlers;

public class CancelBookingCommandHandlerIntegrationTests : IntegrationTestBase
{
    public CancelBookingCommandHandlerIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ShouldCancelBookingAndRestoreSeats()
    {
        var userId = Guid.NewGuid();
        var organizerId = Guid.NewGuid();
        Guid bookingId;
        Guid ticketTypeId;

        using (var arrangeScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)arrangeScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);

            var db = arrangeScope.ServiceProvider.GetRequiredService<AppDbContext>();

            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("Standard").WithQuantity(10).WithPrice(100))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            ticketTypeId = ev.TicketTypes.First().Id;

            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType!.TryReserve(2);
            db.TicketTypes.Update(ticketType);
            await db.SaveChangesAsync();

            var booking = new BookingBuilder(TimeProvider.GetUtcNow())
                .WithUserId(userId)
                .AddItem(ticketTypeId, 2)
                .Build();
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            bookingId = booking.Id;
        }

        var command = new CancelBookingCommand(bookingId, userId, Guid.NewGuid().ToString());

        using (var actScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)actScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);
            var mediator = actScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(command, CancellationToken.None);
        }

        // Обрабатываем Outbox для возврата билетов
        await ProcessOutboxMessagesAsync();

        using (var assertScope = Factory.Services.CreateScope())
        {
            var db = assertScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var booking = await db.Bookings.FindAsync(bookingId);
            booking.Should().NotBeNull();
            booking!.Status.Should().Be(BookingStatus.Cancelled);

            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType.Should().NotBeNull();
            ticketType!.Remaining.Should().Be(10);
        }
    }
}