using EventTicketing.Domain.Entities;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.IntegrationTests.Builders;

public class EventBuilder
{
    private string _title = "Test Event";
    private string _description = "Test Description";
    private DateTime _startDate;
    private DateTime _endDate;
    private string _location = "Test Location";
    private Guid _organizerId = Guid.NewGuid();
    private DateTime _createdAt;
    private readonly FakeTimeProvider _timeProvider;
    private readonly List<TicketType> _ticketTypes = [];

    public EventBuilder(FakeTimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        _startDate = now.AddDays(1);
        _endDate = now.AddDays(2);
        _createdAt = now;
    }

    public EventBuilder WithTitle(string title) { _title = title; return this; }
    public EventBuilder WithDescription(string description) { _description = description; return this; }
    public EventBuilder WithDates(DateTime startDate, DateTime endDate) { _startDate = startDate; _endDate = endDate; return this; }
    public EventBuilder WithOrganizer(Guid organizerId) { _organizerId = organizerId; return this; }
    public EventBuilder WithCreatedAt(DateTime createdAt) { _createdAt = createdAt; return this; }
    public EventBuilder WithLocation(string location) { _location = location; return this; }
    public EventBuilder WithTicketType(Action<TicketTypeBuilder> configure)
    {
        TicketTypeBuilder builder = new();
        configure(builder);
        _ticketTypes.Add(builder.Build());
        return this;
    }

    public Event Build()
    {
        Event ev = new(_title, _description, _startDate, _endDate, _location, _organizerId, _createdAt);
        foreach (TicketType tt in _ticketTypes)
        {
            ev.AddTicketType(tt.Name, tt.Price, tt.Quantity);
        }
        return ev;
    }
}