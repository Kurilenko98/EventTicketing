namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Service responsible for processing expired bookings: releasing reserved
/// tickets and firing domain events.
/// </summary>
public interface IBookingExpiryService
{
    /// <summary>
    /// Finds all pending bookings whose reservation time has elapsed,
    /// releases their inventory, and transitions them to the expired status.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ProcessExpiredBookingsAsync(CancellationToken cancellationToken);
}