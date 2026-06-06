using EventTicketing.Domain.Common;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

namespace EventTicketing.Domain.Entities;

public class Event : BaseEntity
{
    private readonly List<TicketType> _ticketTypes = new();

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public DateTimeOffset StartDate { get; private set; }
    public DateTimeOffset EndDate { get; private set; }
    public string Location { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid OrganizerId { get; private set; }

    public IReadOnlyCollection<TicketType> TicketTypes => _ticketTypes.AsReadOnly();

    public Event(string title, string description, DateTimeOffset startDate, DateTimeOffset endDate,
                 string location, Guid organizerId, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        Title = title;
        Description = description;
        StartDate = startDate;
        EndDate = endDate;
        Location = location;
        OrganizerId = organizerId;
        CreatedAt = createdAt;
        AddDomainEvent(new EventCreatedEvent(Id));
    }

    private Event() { }

    public void UpdateDetails(string title, string description, DateTimeOffset startDate, DateTimeOffset endDate, string location)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title cannot be empty", nameof(title));
        if (startDate >= endDate)
            throw new ArgumentException("End date must be after start date", nameof(endDate));

        Title = title;
        Description = description;
        StartDate = startDate;
        EndDate = endDate;
        Location = location;
        AddDomainEvent(new EventUpdatedEvent(Id));
    }

    public IReadOnlyCollection<Guid> UpdateTicketTypes(IEnumerable<TicketTypeInfo> inputs)
    {
        var inputIds = inputs.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).ToHashSet();
        var toRemove = _ticketTypes.Where(tt => !inputIds.Contains(tt.Id)).ToList();
        var removedIds = toRemove.Select(tt => tt.Id).ToList();

        foreach (var tt in toRemove)
        {
            if (tt.Remaining < tt.Quantity)
            {
                throw new BusinessRuleViolationException(
                    $"Cannot remove ticket type '{tt.Name}' because it has active reservations or sales.");
            }
            _ticketTypes.Remove(tt);
        }

        foreach (var input in inputs)
        {
            if (input.Id.HasValue)
            {
                var existing = _ticketTypes.FirstOrDefault(t => t.Id == input.Id.Value)
                    ?? throw new EntityNotFoundException(nameof(TicketType), input.Id.Value);

                if (existing.Price != input.Price && existing.Remaining < existing.Quantity)
                {
                    throw new BusinessRuleViolationException(
                        $"Cannot change price for ticket type '{existing.Name}' while tickets are reserved or sold.");
                }

                existing.Update(input.Name, input.Price, input.Quantity);
            }
            else
            {
                _ticketTypes.Add(new TicketType(input.Name, input.Price, input.Quantity, Id));
            }
        }

        AddDomainEvent(new EventUpdatedEvent(Id));
        return removedIds;
    }

    public void Delete()
    {
        if (_ticketTypes.Any(tt => tt.Remaining < tt.Quantity))
        {
            throw new BusinessRuleViolationException("Cannot delete an event that has active ticket bookings.");
        }
        AddDomainEvent(new EventDeletedEvent(Id));
    }

    public void EnsureIsUpcoming(DateTimeOffset now)
    {
        if (StartDate <= now)
        {
            throw new BusinessRuleViolationException("Cannot book tickets for past events.");
        }
    }

    public void EnsureCanBeModifiedBy(Guid userId, bool isAdmin)
    {
        if (OrganizerId != userId && !isAdmin)
            throw new UnauthorizedDomainException("Only the organizer or admin can modify this event.");
    }

    public TicketType AddTicketType(string name, decimal price, int quantity)
    {
        var ticketType = new TicketType(name, price, quantity, Id);
        _ticketTypes.Add(ticketType);
        return ticketType;
    }
}