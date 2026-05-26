using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces.Repositories;

public interface IEventRepository
{
    Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Event?> GetByIdWithTicketTypesAsync(Guid id, CancellationToken ct = default);
    void Add(Event ev);
    void Remove(Event ev);
}