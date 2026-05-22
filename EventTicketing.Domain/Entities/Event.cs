using EventTicketing.Domain.Common;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

namespace EventTicketing.Domain.Entities;

public class Event : BaseEntity
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public DateTimeOffset StartDate { get; private set; }
    public DateTimeOffset EndDate { get; private set; }
    public string Location { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid OrganizerId { get; private set; }

    public ICollection<TicketType> TicketTypes { get; private set; } = new List<TicketType>();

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

    public List<Guid> GetTicketTypeIdsToRemove(IEnumerable<TicketTypeInfo> inputs)
    {
        var inputIds = inputs.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).ToHashSet();
        return TicketTypes.Where(tt => !inputIds.Contains(tt.Id)).Select(tt => tt.Id).ToList();
    }

    public void UpdateTicketTypes(IEnumerable<TicketTypeInfo> inputs, bool hasBookingsOnRemovedTypes)
    {
        var inputIds = inputs.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).ToHashSet();
        var toRemove = TicketTypes.Where(tt => !inputIds.Contains(tt.Id)).ToList();

        if (toRemove.Any())
        {
            if (hasBookingsOnRemovedTypes)
                throw new BusinessRuleViolationException(
                    "Cannot delete ticket types that have existing bookings. Consider updating them instead.");
            foreach (var tt in toRemove)
                TicketTypes.Remove(tt);
        }

        foreach (var input in inputs)
        {
            if (input.Id.HasValue)
            {
                var existing = TicketTypes.FirstOrDefault(t => t.Id == input.Id.Value)
                    ?? throw new EntityNotFoundException(nameof(TicketType), input.Id.Value);
                existing.Update(input.Name, input.Price, input.Quantity);
            }
            else
            {
                TicketTypes.Add(new TicketType(input.Name, input.Price, input.Quantity, Id));
            }
        }

        AddDomainEvent(new EventUpdatedEvent(Id));
    }

    public void Delete()
    {
        AddDomainEvent(new EventDeletedEvent(Id));
    }
    public void EnsureIsUpcoming(DateTimeOffset now)
    {
        if (StartDate <= now)
        {
            throw new BusinessRuleViolationException("Cannot book tickets for past events.");
        }
    }
}