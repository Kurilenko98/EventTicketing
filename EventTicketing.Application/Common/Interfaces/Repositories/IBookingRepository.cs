using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces.Repositories;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Booking?> GetByIdWithItemsAsync(Guid id, CancellationToken ct = default);
    void Add(Booking booking);
    void AddTickets(IEnumerable<Ticket> tickets);
}