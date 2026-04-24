using EventTicketing.Domain.Entities;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.IntegrationTests.Builders;

public class TicketTypeBuilder
{
    private string _name = "Standard";
    private decimal _price = 100;
    private int _quantity = 10;
    private Guid _eventId = Guid.NewGuid();

    public TicketTypeBuilder(FakeTimeProvider timeProvider) { }

    public TicketTypeBuilder WithName(string name) { _name = name; return this; }
    public TicketTypeBuilder WithPrice(decimal price) { _price = price; return this; }
    public TicketTypeBuilder WithQuantity(int quantity) { _quantity = quantity; return this; }
    public TicketTypeBuilder WithEventId(Guid eventId) { _eventId = eventId; return this; }

    public TicketType Build()
    {
        return new TicketType(_name, _price, _quantity, _eventId);
    }
}