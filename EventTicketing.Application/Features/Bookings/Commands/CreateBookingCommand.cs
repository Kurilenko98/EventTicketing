using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Command to reserve tickets for a specific event and ticket type.
/// </summary>
public record CreateBookingCommand(
    Guid EventId,
    Guid TicketTypeId,
    int Quantity,
    string IdempotencyKey
) : IRequest<CreateBookingResult>, IIdempotentCommand<CreateBookingResult>;

/// <summary>
/// Result returned after successfully reserving tickets. Includes the new
/// booking ID and its expiration time.
/// </summary>
public record CreateBookingResult(Guid BookingId, DateTimeOffset ExpiresAt);