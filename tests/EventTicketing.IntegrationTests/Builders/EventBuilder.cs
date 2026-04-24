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
    private FakeTimeProvider _timeProvider;
    private readonly List<TicketType> _ticketTypes = new();

    public EventBuilder(FakeTimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        _startDate = now.AddDays(1);
        _endDate = now.AddDays(2);
        _createdAt = now;
    }

    public EventBuilder WithTitle(string title) { _title = title; return this; }
    public EventBuilder WithDescription(string description) { _description = description; return this; }
    public EventBuilder WithDates(DateTime startDate, DateTime endDate) { _startDate = startDate; _endDate = endDate; return this; }
    public EventBuilder WithOrganizer(Guid organizerId) { _organizerId = organizerId; return this; }
    public EventBuilder WithCreatedAt(DateTime createdAt) { _createdAt = createdAt; return this; }
    public EventBuilder WithTicketType(Action<TicketTypeBuilder> configure)
    {
        var builder = new TicketTypeBuilder(_timeProvider);
        configure(builder);
        _ticketTypes.Add(builder.Build());
        return this;
    }

    public Event Build()
    {
        var ev = new Event(_title, _description, _startDate, _endDate, _location, _organizerId, _createdAt);
        foreach (var tt in _ticketTypes)
            ev.TicketTypes.Add(tt);
        return ev;
    }
}