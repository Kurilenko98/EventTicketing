using EventTicketing.Domain.Entities;

namespace EventTicketing.Domain.Services;

/// <summary>
/// Default implementation of <see cref="IBookingCancellationService"/>.
/// Requires that the <see cref="BookingItem.TicketType"/> navigation property
/// is eagerly loaded; otherwise an <see cref="InvalidOperationException"/> is thrown.
/// </summary>
internal sealed class BookingCancellationService : IBookingCancellationService
{
    /// <inheritdoc/>
    public void CancelBooking(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ReleaseInventory(booking);
        booking.Cancel();
    }

    /// <inheritdoc/>
    public void ExpireBooking(Booking booking, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ReleaseInventory(booking);
        booking.Expire(now);
    }

    /// <summary>
    /// Iterates through all booking items and calls <see cref="TicketType.Release"/>
    /// on each associated ticket type. The <see cref="BookingItem.TicketType"/>
    /// navigation must be loaded.
    /// </summary>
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