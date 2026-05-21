using System.Threading;
using System.Threading.Tasks;

namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Service for processing expired bookings.
/// </summary>
public interface IBookingExpiryService
{
    /// <summary>Performs mass expiration of reservations and ticket refunds.</summary>
    Task ProcessExpiredBookingsAsync(CancellationToken cancellationToken);
}