using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Command to cancel an existing booking and release reserved tickets.
/// </summary>
public record CancelBookingCommand(
    Guid BookingId,
    string IdempotencyKey
) : IRequest<Unit>, IIdempotentCommand;