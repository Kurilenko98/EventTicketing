using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.TestServices;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests.Handlers;

public class CreateBookingCommandHandlerIntegrationTests : IntegrationTestBase
{
    public CreateBookingCommandHandlerIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ShouldCreateBookingAndDecreaseRemaining()
    {
        var organizerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        Guid eventId;
        Guid ticketTypeId;

        using (var arrangeScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)arrangeScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);

            var db = arrangeScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ev = new EventBuilder(TimeProvider)
                .WithTitle("Test Event")
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("Standard").WithQuantity(10).WithPrice(100))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();

            eventId = ev.Id;
            ticketTypeId = ev.TicketTypes.First().Id;
        }

        var command = new CreateBookingCommand(userId, eventId, ticketTypeId, 3, Guid.NewGuid().ToString());

        CreateBookingResult result;
        using (var actScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)actScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);
            var mediator = actScope.ServiceProvider.GetRequiredService<IMediator>();
            result = await mediator.Send(command, CancellationToken.None);
        }

        using (var assertScope = Factory.Services.CreateScope())
        {
            var db = assertScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var updatedTicketType = await db.TicketTypes.FindAsync(ticketTypeId);
            updatedTicketType.Should().NotBeNull();
            updatedTicketType!.Remaining.Should().Be(7);

            var booking = await db.Bookings
                .Include(b => b.Items)
                .FirstOrDefaultAsync(b => b.Id == result.BookingId);
            booking.Should().NotBeNull();
            booking.Items.Sum(i => i.Quantity).Should().Be(3);
            booking.ExpiresAt.Should().BeCloseTo(TimeProvider.GetUtcNow().AddMinutes(10), TimeSpan.FromSeconds(2));
        }
    }

    [Fact]
    public async Task ShouldThrowWhenNotEnoughTickets()
    {
        var organizerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        Guid eventId;
        Guid ticketTypeId;

        using (var arrangeScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)arrangeScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);

            var db = arrangeScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("VIP").WithQuantity(1).WithPrice(200))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();

            eventId = ev.Id;
            ticketTypeId = ev.TicketTypes.First().Id;
        }

        var command = new CreateBookingCommand(userId, eventId, ticketTypeId, 2, Guid.NewGuid().ToString());

        using (var actScope = Factory.Services.CreateScope())
        {
            var userService = (FakeCurrentUserService)actScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            userService.SetUser(userId);
            var mediator = actScope.ServiceProvider.GetRequiredService<IMediator>();
            Func<Task> act = async () => await mediator.Send(command, CancellationToken.None);
            await act.Should().ThrowAsync<BusinessRuleViolationException>();
        }
    }
}