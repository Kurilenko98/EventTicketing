using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces.Repositories;

public interface IEventRepository
{
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Event?> GetByIdWithTicketTypesAsync(Guid id, CancellationToken ct = default);
    void Add(Event ev);
    void Remove(Event ev);
    Task<bool> HasBookingsAsync(Guid eventId, CancellationToken ct = default);
    Task<bool> AnyTicketTypeHasBookingsAsync(IEnumerable<Guid> ticketTypeIds, CancellationToken ct = default);
}