using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(Guid BookingId, Guid UserId)
    : IIdempotentCommand<ConfirmBookingResult>, IConcurrentCommand;

    public record ConfirmBookingResult(List<string> TicketNumbers);
}