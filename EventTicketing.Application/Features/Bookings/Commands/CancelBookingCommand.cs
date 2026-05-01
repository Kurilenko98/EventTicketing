using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CancelBookingCommand(Guid BookingId, Guid UserId)
    : IIdempotentCommand, IConcurrentCommand;
}