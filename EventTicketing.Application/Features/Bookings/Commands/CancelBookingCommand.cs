using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CancelBookingCommand(Guid BookingId) : IRequest<Unit>;
}