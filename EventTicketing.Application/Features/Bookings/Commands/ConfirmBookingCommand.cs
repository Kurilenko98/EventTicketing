using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(
    Guid BookingId,
    Guid UserId,
    string IdempotencyKey
) : IRequest<ConfirmBookingResult>, IIdempotentCommand<ConfirmBookingResult>,
    IConcurrentCommand, ITransactionalCommand, IUserRequest;

    //public record ConfirmBookingCommand(Guid BookingId, Guid UserId)
    //: IRequest<ConfirmBookingResult>, IIdempotentCommand<ConfirmBookingResult>,
    //  IConcurrentCommand, ITransactionalCommand, IUserRequest;

    /// <summary>
    /// Result returned after confirming a booking.
    /// </summary>
    public record ConfirmBookingResult(List<string> TicketNumbers);
}