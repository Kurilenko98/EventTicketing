using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Repositories;

public class EventRepository : IEventRepository
{
    private readonly AppDbContext _context;

    public EventRepository(AppDbContext context) => _context = context;

    public Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _context.Events.FindAsync([id], ct).AsTask();

    public async Task<Event?> GetByIdWithTicketTypesAsync(Guid id, CancellationToken ct = default)
        => await _context.Events
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public void Add(Event ev) => _context.Events.Add(ev);
    public void Remove(Event ev) => _context.Events.Remove(ev);

    public Task<bool> HasBookingsAsync(Guid eventId, CancellationToken ct = default)
    {
        return _context.BookingItems
            .AnyAsync(bi => bi.TicketType != null && bi.TicketType.EventId == eventId, ct);
    }

    public Task<bool> AnyTicketTypeHasBookingsAsync(IEnumerable<Guid> ticketTypeIds, CancellationToken ct = default)
    {
        var ids = ticketTypeIds.ToList();
        return _context.BookingItems.AnyAsync(bi => ids.Contains(bi.TicketTypeId), ct);
    }
}