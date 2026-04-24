using EventTicketing.Domain.Entities;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.IntegrationTests.Builders;

public class BookingBuilder
{
    private Guid _userId = Guid.NewGuid();
    private DateTime _expiresAt;
    private DateTime _createdAt;
    private readonly List<(Guid TicketTypeId, int Quantity)> _items = new();

    public BookingBuilder(FakeTimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        _createdAt = now;
        _expiresAt = now.AddMinutes(10);
    }

    public BookingBuilder WithUserId(Guid userId) { _userId = userId; return this; }
    public BookingBuilder WithExpiresAt(DateTime expiresAt) { _expiresAt = expiresAt; return this; }
    public BookingBuilder WithCreatedAt(DateTime createdAt) { _createdAt = createdAt; return this; }
    public BookingBuilder AddItem(Guid ticketTypeId, int quantity)
    {
        _items.Add((ticketTypeId, quantity));
        return this;
    }

    public Booking Build()
    {
        var booking = new Booking(_userId, _expiresAt, _createdAt);
        foreach (var (ticketTypeId, quantity) in _items)
            booking.AddItem(ticketTypeId, quantity);
        return booking;
    }
}