using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Repositories;

/// <summary>
/// Implementation of <see cref="IBookingRepository"/> using EF Core.
/// </summary>
public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _context;

    /// <summary>
    /// Initializes a new instance with the application database context.
    /// </summary>
    public BookingRepository(AppDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _context.Bookings.FindAsync([id], ct).AsTask();

    /// <inheritdoc/>
    public async Task<Booking?> GetByIdWithItemsAsync(Guid id, CancellationToken ct = default)
        => await _context.Bookings
            .Include(b => b.Items)
                .ThenInclude(i => i.TicketType)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    /// <inheritdoc/>
    public void Add(Booking booking) => _context.Bookings.Add(booking);

    /// <summary>
    /// Registers the given tickets as Added. Required because EF Core treats
    /// client-generated Guid entities in tracked navigation collections as Modified.
    /// </summary>
    public void AddTickets(IEnumerable<Ticket> tickets)
    {
        _context.Tickets.AddRange(tickets);
    }
}