using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces.Repositories;

/// <summary>
/// Contract for persistence operations on <see cref="Event"/> aggregates.
/// </summary>
public interface IEventRepository
{
    /// <summary>
    /// Retrieves an event by its identifier without related data.
    /// </summary>
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves an event with its <see cref="TicketType"/> collection,
    /// which is required for booking and modification commands.
    /// </summary>
    Task<Event?> GetByIdWithTicketTypesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Registers a new <see cref="Event"/> aggregate.
    /// </summary>
    void Add(Event ev);

    /// <summary>
    /// Marks an existing <see cref="Event"/> aggregate for deletion.
    /// </summary>
    void Remove(Event ev);

    /// <summary>
    /// Determines whether any booking items reference the given event.
    /// </summary>
    Task<bool> HasBookingsAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>
    /// Determines whether any of the specified ticket types have associated
    /// booking items.
    /// </summary>
    Task<bool> AnyTicketTypeHasBookingsAsync(IEnumerable<Guid> ticketTypeIds, CancellationToken ct = default);
}