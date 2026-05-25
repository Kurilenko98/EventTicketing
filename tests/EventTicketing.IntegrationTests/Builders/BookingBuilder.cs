using EventTicketing.Domain.Entities;

namespace EventTicketing.IntegrationTests.Builders;

public class BookingBuilder
{
    private Guid _userId = Guid.NewGuid();
    private DateTimeOffset _createdAt = DateTimeOffset.UtcNow;
    private TimeSpan _reservationDuration = TimeSpan.FromMinutes(10);
    private readonly List<(TicketType ticketType, int quantity)> _items = new();

    public BookingBuilder WithUserId(Guid userId) { _userId = userId; return this; }
    public BookingBuilder WithCreatedAt(DateTimeOffset createdAt) { _createdAt = createdAt; return this; }
    public BookingBuilder WithReservationDuration(TimeSpan duration) { _reservationDuration = duration; return this; }
    public BookingBuilder WithItem(TicketType ticketType, int quantity) { _items.Add((ticketType, quantity)); return this; }

    public Booking Build()
    {
        var booking = new Booking(_userId, _createdAt, _reservationDuration);
        foreach (var (ticketType, quantity) in _items)
            booking.AddItem(ticketType, quantity);
        return booking;
    }
}