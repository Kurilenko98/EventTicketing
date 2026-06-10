using EventTicketing.Domain.Common;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

namespace EventTicketing.Domain.Entities;

/// <summary>
/// Represents a ticketed event. Root aggregate that owns a collection of
/// <see cref="TicketType"/> entries.
/// </summary>
public class Event : BaseEntity
{
    private readonly List<TicketType> _ticketTypes = new();

    /// <summary>
    /// Unique identifier of the event.
    /// </summary>
    public Guid Id { get; private set; }

    /// <summary>
    /// The event title.
    /// </summary>
    public string Title { get; private set; } = null!;

    /// <summary>
    /// The event description.
    /// </summary>
    public string Description { get; private set; } = null!;

    /// <summary>
    /// When the event starts.
    /// </summary>
    public DateTimeOffset StartDate { get; private set; }

    /// <summary>
    /// When the event ends. Must be after <see cref="StartDate"/>.
    /// </summary>
    public DateTimeOffset EndDate { get; private set; }

    /// <summary>
    /// The physical or virtual location of the event.
    /// </summary>
    public string Location { get; private set; } = null!;

    /// <summary>
    /// Timestamp when the event was created in the system.
    /// </summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// The user who organizes the event.
    /// </summary>
    public Guid OrganizerId { get; private set; }

    /// <summary>
    /// The ticket types available for this event.
    /// </summary>
    public IReadOnlyCollection<TicketType> TicketTypes => _ticketTypes.AsReadOnly();

    /// <summary>
    /// Creates a new event and raises an <see cref="EventCreatedEvent"/>.
    /// </summary>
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

    /// <summary>
    /// Parameterless constructor for EF Core materialization.
    /// </summary>
    private Event() { }

    /// <summary>
    /// Updates the event details and raises an <see cref="EventUpdatedEvent"/>.
    /// </summary>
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

    /// <summary>
    /// Synchronizes the ticket type collection with the provided input. Returns
    /// the IDs of removed ticket types for downstream cache invalidation.
    /// </summary>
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

        return removedIds;
    }

    /// <summary>
    /// Marks the event for deletion. Raises an <see cref="EventDeletedEvent"/>.
    /// Fails if any ticket type has active reservations.
    /// </summary>
    public void Delete()
    {
        if (_ticketTypes.Any(tt => tt.Remaining < tt.Quantity))
        {
            throw new BusinessRuleViolationException("Cannot delete an event that has active ticket bookings.");
        }
        AddDomainEvent(new EventDeletedEvent(Id));
    }

    /// <summary>
    /// Ensures the event has not already started. Used to prevent bookings on
    /// past events.
    /// </summary>
    public void EnsureIsUpcoming(DateTimeOffset now)
    {
        if (StartDate <= now)
        {
            throw new BusinessRuleViolationException("Cannot book tickets for past events.");
        }
    }

    /// <summary>
    /// Verifies that the given user is either the organizer of the event or an admin.
    /// </summary>
    public void EnsureCanBeModifiedBy(Guid userId, bool isAdmin)
    {
        if (OrganizerId != userId && !isAdmin)
            throw new UnauthorizedDomainException("Only the organizer or admin can modify this event.");
    }

    /// <summary>
    /// Adds a new ticket type to the event and returns the created entity.
    /// </summary>
    public TicketType AddTicketType(string name, decimal price, int quantity)
    {
        var ticketType = new TicketType(name, price, quantity, Id);
        _ticketTypes.Add(ticketType);
        return ticketType;
    }
}