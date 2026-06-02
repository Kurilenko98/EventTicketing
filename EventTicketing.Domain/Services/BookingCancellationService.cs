using EventTicketing.Domain.Entities;

namespace EventTicketing.Domain.Services;

/// <summary>
/// Domain service for coordinating cancellations and expirations of reservations.
/// </summary>
internal sealed class BookingCancellationService : IBookingCancellationService
{
    public void CancelBooking(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ReleaseInventory(booking);
        booking.Cancel();
    }

    public void ExpireBooking(Booking booking, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ReleaseInventory(booking);
        booking.Expire(now);
    }

    private static void ReleaseInventory(Booking booking)
    {
        foreach (var item in booking.Items)
        {
            if (item.TicketType is null)
            {
                throw new InvalidOperationException(
                    $"Navigation property '{nameof(item.TicketType)}' is not loaded for booking item '{item.Id}'. " +
                    "The domain service requires explicit eager loading of related aggregates to guarantee core invariants.");
            }
            item.TicketType.Release(item.Quantity);
        }
    }
}