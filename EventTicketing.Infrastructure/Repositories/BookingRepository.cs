using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Repositories;

public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _context;

    public BookingRepository(AppDbContext context) => _context = context;

    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _context.Bookings.FindAsync([id], ct).AsTask();

    public async Task<Booking?> GetByIdWithItemsAsync(Guid id, CancellationToken ct = default)
        => await _context.Bookings
            .Include(b => b.Items)
                .ThenInclude(i => i.TicketType)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
    public void AddTickets(IEnumerable<Ticket> tickets)
    {
        foreach (var ticket in tickets)
            _context.Tickets.Add(ticket); // Явный Add форсирует EntityState.Added → INSERT
    }
    public void Add(Booking booking) => _context.Bookings.Add(booking);
}