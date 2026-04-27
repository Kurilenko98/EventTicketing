using EventTicketing.Domain.Entities;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.IntegrationTests.Builders;

public class BookingBuilder
{
    private Guid _userId = Guid.NewGuid();
    private readonly FakeTimeProvider _timeProvider;
    private readonly List<(Guid TicketTypeId, int Quantity)> _items = new();

    public BookingBuilder(FakeTimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public BookingBuilder WithUserId(Guid userId) { _userId = userId; return this; }
    public BookingBuilder AddItem(Guid ticketTypeId, int quantity)
    {
        _items.Add((ticketTypeId, quantity));
        return this;
    }

    public Booking Build()
    {
        var booking = new Booking(_userId, _timeProvider);
        foreach (var (ticketTypeId, quantity) in _items)
            booking.AddItem(ticketTypeId, quantity);
        return booking;
    }
}