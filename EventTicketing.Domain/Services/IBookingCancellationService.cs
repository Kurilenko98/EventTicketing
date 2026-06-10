using EventTicketing.Domain.Entities;

namespace EventTicketing.Domain.Services;

/// <summary>
/// Domain service contract for coordinating the cancellation and expiration
/// of bookings. Ensures inventory release happens before the status transition.
/// </summary>
public interface IBookingCancellationService
{
    /// <summary>
    /// Releases the reserved inventory and cancels the booking.
    /// </summary>
    void CancelBooking(Booking booking);

    /// <summary>
    /// Releases the reserved inventory and expires the booking.
    /// </summary>
    void ExpireBooking(Booking booking, DateTimeOffset now);
}