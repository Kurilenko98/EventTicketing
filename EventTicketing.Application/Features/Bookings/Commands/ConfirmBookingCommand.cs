using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(Guid BookingId, Guid UserId)
    : IRequest<ConfirmBookingResult>, IConcurrentCommand, IIdempotentCommand<ConfirmBookingResult>;

    public record ConfirmBookingResult(List<string> TicketNumbers);
}