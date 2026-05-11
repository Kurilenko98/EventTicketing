using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(Guid BookingId, Guid UserId)
    : IRequest<ConfirmBookingResult>, IIdempotentCommand<ConfirmBookingResult>,
      IConcurrentCommand, ITransactionalCommand, IUserRequest;
    public record ConfirmBookingResult(List<string> TicketNumbers);
}