using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CreateBookingCommand(Guid UserId, Guid EventId, Guid TicketTypeId, int Quantity)
    : IIdempotentCommand<CreateBookingResult>, IConcurrentCommand;

    public record CreateBookingResult(Guid BookingId, DateTimeOffset ExpiresAt);
}