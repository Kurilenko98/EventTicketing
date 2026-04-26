using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Enums.EventTicketing.Domain.Enums;
using Microsoft.Extensions.Time.Testing;
using System;
using System.Linq;
using Xunit;

namespace EventTicketing.Domain.UnitTests;

public class BookingTests
{
    private readonly FakeTimeProvider _timeProvider;

    public BookingTests()
    {
        _timeProvider = new FakeTimeProvider(DateTimeOffset.UtcNow);
    }

    [Fact]
    public void Confirm_WhenPendingAndNotExpired_ChangesStatusAndGeneratesTickets()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(2);

        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(10).UtcDateTime, _timeProvider.GetUtcNow().UtcDateTime);
        booking.AddItem(ticketType.Id, 2);
        booking.Items.First().TicketType = ticketType; // internal set

        // Act
        booking.Confirm(_timeProvider);

        // Assert
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(2, booking.Tickets.Count);
        Assert.All(booking.Tickets, t => Assert.Equal(ticketType.Id, t.TicketTypeId));
        Assert.All(booking.Tickets, t => Assert.Equal(booking.Id, t.BookingId));
    }

    [Fact]
    public void Confirm_WhenExpired_ThrowsInvalidOperationException()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(-1).UtcDateTime, _timeProvider.GetUtcNow().AddMinutes(-10).UtcDateTime);
        booking.AddItem(ticketType.Id, 1);
        booking.Items.First().TicketType = ticketType;

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => booking.Confirm(_timeProvider));
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ThrowsInvalidOperationException()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(10).UtcDateTime, _timeProvider.GetUtcNow().UtcDateTime);
        booking.AddItem(ticketType.Id, 1);
        booking.Items.First().TicketType = ticketType;
        booking.Confirm(_timeProvider); // подтверждаем

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => booking.Confirm(_timeProvider));
    }

    [Fact]
    public void Cancel_WhenPending_ReturnsQuantitiesAndChangesStatus()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(2);

        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(10).UtcDateTime, _timeProvider.GetUtcNow().UtcDateTime);
        booking.AddItem(ticketType.Id, 2);
        booking.Items.First().TicketType = ticketType;

        // Act
        booking.Cancel();

        // Assert
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(10, ticketType.Remaining);
    }

    [Fact]
    public void Cancel_WhenConfirmed_ReturnsQuantitiesAndChangesStatus()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(2);
        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(10).UtcDateTime, _timeProvider.GetUtcNow().UtcDateTime);
        booking.AddItem(ticketType.Id, 2);
        booking.Items.First().TicketType = ticketType;
        booking.Confirm(_timeProvider);

        // Act
        booking.Cancel();

        // Assert
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(10, ticketType.Remaining);
        Assert.All(booking.Tickets, t => Assert.Equal(TicketStatus.Refunded, t.Status));
    }

    [Fact]
    public void Expire_WhenPending_ReturnsQuantitiesAndChangesStatusToExpired()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(2);
        var booking = new Booking(Guid.NewGuid(), _timeProvider.GetUtcNow().AddMinutes(-1).UtcDateTime, _timeProvider.GetUtcNow().AddMinutes(-10).UtcDateTime);
        booking.AddItem(ticketType.Id, 2);
        booking.Items.First().TicketType = ticketType;

        // Act
        booking.Expire();

        // Assert
        Assert.Equal(BookingStatus.Expired, booking.Status);
        Assert.Equal(10, ticketType.Remaining);
    }
}