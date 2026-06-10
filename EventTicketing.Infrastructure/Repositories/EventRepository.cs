using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Repositories;

/// <summary>
/// Implementation of <see cref="IEventRepository"/> using EF Core.
/// </summary>
public class EventRepository : IEventRepository
{
    private readonly AppDbContext _context;

    /// <summary>
    /// Initializes a new instance with the application database context.
    /// </summary>
    public EventRepository(AppDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _context.Events.FindAsync([id], ct).AsTask();

    /// <inheritdoc/>
    public async Task<Event?> GetByIdWithTicketTypesAsync(Guid id, CancellationToken ct = default)
        => await _context.Events
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    /// <inheritdoc/>
    public void Add(Event ev) => _context.Events.Add(ev);

    /// <inheritdoc/>
    public void Remove(Event ev) => _context.Events.Remove(ev);

    /// <inheritdoc/>
    public Task<bool> HasBookingsAsync(Guid eventId, CancellationToken ct = default)
    {
        return _context.BookingItems
            .AnyAsync(bi => bi.TicketType != null && bi.TicketType.EventId == eventId, ct);
    }

    /// <inheritdoc/>
    public Task<bool> AnyTicketTypeHasBookingsAsync(IEnumerable<Guid> ticketTypeIds, CancellationToken ct = default)
    {
        var ids = ticketTypeIds.ToList();
        return _context.BookingItems.AnyAsync(bi => ids.Contains(bi.TicketTypeId), ct);
    }
}