using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(
    Guid BookingId,
    string IdempotencyKey
) : IRequest<ConfirmBookingResult>, IIdempotentCommand<ConfirmBookingResult>,
    IConcurrentCommand, ITransactionalCommand;

    /// <summary>
    /// Result returned after confirming a booking.
    /// </summary>
    public record ConfirmBookingResult(List<string> TicketNumbers);
}