// EventTicketing.Infrastructure/Repositories/BookingRepository.cs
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

    /// <summary>
    /// Explicitly registers tickets in EntityState.Added.
    /// EF Core treats client-generated Guid entities in tracked navigation collections
    /// as Modified rather than Added. See: https://github.com/dotnet/efcore/issues/15274
    /// Uses AddRange for optimal batch processing.
    /// </summary>
    public void AddTickets(IEnumerable<Ticket> tickets)
    {
        _context.Tickets.AddRange(tickets);
    }

    public void Add(Booking booking) => _context.Bookings.Add(booking);
}