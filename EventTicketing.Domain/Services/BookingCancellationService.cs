using EventTicketing.Domain.Entities;

namespace EventTicketing.Domain.Services;

/// <summary>
/// The domain service for conferences corresponds to the level and resolution of tickets.
/// </summary>
public class BookingCancellationService
{
    /// <summary>
    /// Releases reserved tickets and cancels the reservation.
    /// Requires <see cref="Booking.Items"/> to be loaded with the <see cref="BookingItem.TicketType"/> navigation property.
    /// </summary>
    public void CancelBooking(Booking booking)
    {
        foreach (var item in booking.Items)
        {
            item.TicketType?.Release(item.Quantity);
        }
        booking.Cancel();
    }
    public void ExpireBooking(Booking booking, DateTimeOffset now)
    {
        foreach (var item in booking.Items)
        {
            item.TicketType?.Release(item.Quantity);
        }
        booking.Expire(now);
    }
}