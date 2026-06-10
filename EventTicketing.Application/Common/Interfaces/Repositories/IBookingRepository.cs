using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces.Repositories;

/// <summary>
/// Contract for persistence operations on <see cref="Booking"/> aggregates.
/// </summary>
public interface IBookingRepository
{
    /// <summary>
    /// Retrieves a booking by its identifier without eager-loaded related data.
    /// </summary>
    /// <param name="id">The booking identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The booking if found; otherwise <c>null</c>.</returns>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a booking with its <see cref="BookingItem"/> collection and the
    /// nested <see cref="TicketType"/> references. The latter is mandatory for
    /// cancellation/expiration workflows; without them <see cref="Domain.Services.IBookingCancellationService"/>
    /// will throw an <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <param name="id">The booking identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<Booking?> GetByIdWithItemsAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Registers a new <see cref="Booking"/> aggregate in the change tracker.
    /// </summary>
    void Add(Booking booking);

    /// <summary>
    /// Explicitly marks the provided <see cref="Ticket"/> entities as Added.
    /// Required because EF Core treats client-generated Guid entities in tracked
    /// navigation collections as Modified rather than Added.
    /// </summary>
    void AddTickets(IEnumerable<Ticket> tickets);
}