using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CreateBookingCommand(
    Guid EventId,
    Guid TicketTypeId,
    int Quantity,
    string IdempotencyKey
) : IRequest<CreateBookingResult>, IIdempotentCommand<CreateBookingResult>,
    IConcurrentCommand, ITransactionalCommand;

    /// <summary>
    /// Result returned after successfully reserving tickets.
    /// </summary>
    public record CreateBookingResult(Guid BookingId, DateTimeOffset ExpiresAt);

}