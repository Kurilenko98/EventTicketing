using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.Domain.UnitTests;

public class BookingTests
{
    private static string TestTicketNumber() => $"TEST-{Guid.NewGuid():N}";
    private readonly FakeTimeProvider _timeProvider;

    private static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(10);
    public BookingTests()
    {
        _timeProvider = new FakeTimeProvider(DateTimeOffset.UtcNow);
    }
    private Booking CreateTestBooking(Guid? userId = null, DateTimeOffset? createdAt = null)
    {
        return new Booking(
            userId ?? Guid.NewGuid(),
            createdAt ?? _timeProvider.GetUtcNow(),
            DefaultDuration);
    }

    [Fact]
    public void Confirm_WhenPendingAndNotExpired_ChangesStatusAndGeneratesTickets()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 2);

        // Act
        var numbers = Enumerable.Range(0, 2).Select(_ => TestTicketNumber()).ToList();
        booking.Confirm(_timeProvider.GetUtcNow(), numbers);


        // Assert
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(2, booking.Tickets.Count);
        Assert.All(booking.Tickets, t => Assert.Equal(ticketType.Id, t.TicketTypeId));
        Assert.All(booking.Tickets, t => Assert.Equal(booking.Id, t.BookingId));
    }

    [Fact]
    public void Cancel_WhenPending_GeneratesCancelledEventAndChangesStatus()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 2);

        // Act
        booking.Cancel();

        // Assert
        Assert.Equal(BookingStatus.Cancelled, booking.Status);

        var evt = Assert.Single(booking.DomainEvents);
        Assert.IsType<BookingCancelledEvent>(evt);
        var cancelEvent = (BookingCancelledEvent)evt;
        Assert.Single(cancelEvent.Items);
        Assert.Equal(ticketType.Id, cancelEvent.Items.First().TicketTypeId);
        Assert.Equal(2, cancelEvent.Items.First().Quantity);
    }

    [Fact]
    public void Cancel_WhenConfirmed_GeneratesCancelledEventRefundsTicketsAndChangesStatus()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 2);
        var numbers = Enumerable.Range(0, 2).Select(_ => TestTicketNumber()).ToList();
        booking.Confirm(_timeProvider.GetUtcNow(), numbers);

        // Act
        booking.Cancel();

        // Assert
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.All(booking.Tickets, t => Assert.Equal(TicketStatus.Refunded, t.Status));

        // Должно быть два события: BookingConfirmedEvent и BookingCancelledEvent
        Assert.Contains(booking.DomainEvents, e => e is BookingCancelledEvent);
        var cancelEvent = booking.DomainEvents.OfType<BookingCancelledEvent>().First();
        Assert.Single(cancelEvent.Items);
        Assert.Equal(ticketType.Id, cancelEvent.Items.First().TicketTypeId);
        Assert.Equal(2, cancelEvent.Items.First().Quantity);
    }

    [Fact]
    public void Expire_WhenPending_GeneratesExpiredEventAndChangesStatus()
    {
        // Arrange
        var expectedEventId = Guid.NewGuid();
        var ticketType = new TicketType("Standard", 100, 10, expectedEventId);
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 2);

        var now = _timeProvider.GetUtcNow().AddMinutes(15);
        _timeProvider.SetUtcNow(now);

        // Act
        booking.Expire(now);

        // Assert
        Assert.Equal(BookingStatus.Expired, booking.Status);

        var evt = Assert.Single(booking.DomainEvents);
        var expireEvent = Assert.IsType<BookingExpiredEvent>(evt);

        var itemInfo = Assert.Single(expireEvent.Items);
        Assert.Equal(ticketType.Id, itemInfo.TicketTypeId);
        Assert.Equal(2, itemInfo.Quantity);

        Assert.Contains(expectedEventId, expireEvent.AffectedEventIds);
    }
    [Fact]
    public void EnsureCanBeManagedBy_OwnerOrAdmin_DoesNotThrow()
    {
        var booking = CreateTestBooking();
        var ownerId = booking.UserId;
        booking.EnsureCanBeManagedBy(ownerId, false);
        booking.EnsureCanBeManagedBy(Guid.NewGuid(), true);
    }

    [Fact]
    public void EnsureCanBeManagedBy_NonOwnerNonAdmin_ThrowsUnauthorized()
    {
        var booking = CreateTestBooking();
        Assert.Throws<UnauthorizedDomainException>(() => booking.EnsureCanBeManagedBy(Guid.NewGuid(), false));
    }
    [Fact]
    public void Confirm_WhenExpired_ThrowsBusinessRuleViolationException()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking(); // ExpiresAt = CreatedAt + 10 минут
        booking.AddItem(ticketType, 1);

        // Сдвигаем время гарантированно за границу истечения
        _timeProvider.SetUtcNow(_timeProvider.GetUtcNow().AddMinutes(16));
        var currentUtcTime = _timeProvider.GetUtcNow();
        var numbers = new List<string> { TestTicketNumber() };

        // Act & Assert
        Assert.Throws<BusinessRuleViolationException>(() =>
            booking.Confirm(currentUtcTime, numbers));
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ThrowsBusinessRuleViolationException()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 1);
        var numbers = Enumerable.Range(0, 1).Select(_ => TestTicketNumber()).ToList();

        // Первая успешная конфирмация
        booking.Confirm(_timeProvider.GetUtcNow(), numbers);

        // Act & Assert
        Assert.Throws<BusinessRuleViolationException>(() =>
            booking.Confirm(_timeProvider.GetUtcNow(), numbers));
    }

    [Fact]
    public void Confirm_WhenTicketCountMismatch_ThrowsBusinessRuleViolationException()
    {
        // Arrange
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var booking = CreateTestBooking();
        booking.AddItem(ticketType, 2); // Ожидаем 2 билета
        var invalidNumbers = new List<string> { TestTicketNumber() }; // Передаем только 1

        // Act & Assert
        Assert.Throws<BusinessRuleViolationException>(() =>
            booking.Confirm(_timeProvider.GetUtcNow(), invalidNumbers));
    }

}