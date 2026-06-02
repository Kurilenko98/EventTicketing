using EventTicketing.Domain.Entities;

namespace EventTicketing.Domain.Services;

public interface IBookingCancellationService
{
    void CancelBooking(Booking booking);
    void ExpireBooking(Booking booking, DateTimeOffset now);
}