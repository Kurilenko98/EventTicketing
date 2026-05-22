using EventTicketing.Domain.Entities;

namespace EventTicketing.IntegrationTests.Builders;

public class BookingBuilder
{
    private Guid _userId = Guid.NewGuid();
    private DateTimeOffset _createdAt;
    private readonly List<(TicketType TicketType, int Quantity)> _items = new();

    public BookingBuilder(DateTimeOffset createdAt)
    {
        _createdAt = createdAt;
    }

    public BookingBuilder WithUserId(Guid userId)
    {
        _userId = userId;
        return this;
    }

    public BookingBuilder AddItem(TicketType ticketType, int quantity)
    {
        _items.Add((ticketType, quantity));
        return this;
    }

    public Booking Build()
    {
        var booking = new Booking(_userId, _createdAt);
        foreach (var (ticketType, quantity) in _items)
            booking.AddItem(ticketType, quantity);
        return booking;
    }
}