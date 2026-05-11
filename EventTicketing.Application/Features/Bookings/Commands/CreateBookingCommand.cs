using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CreateBookingCommand(Guid UserId, Guid EventId, Guid TicketTypeId, int Quantity)
    : IRequest<CreateBookingResult>, IIdempotentCommand<CreateBookingResult>,
      IConcurrentCommand, ITransactionalCommand, IUserRequest;

    public record CreateBookingResult(Guid BookingId, DateTimeOffset ExpiresAt);

}