using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Command to confirm a pending booking and generate tickets.
/// </summary>
public record ConfirmBookingCommand(
    Guid BookingId,
    string IdempotencyKey
) : IRequest<ConfirmBookingResult>, IIdempotentCommand<ConfirmBookingResult>;

/// <summary>
/// Result returned after confirming a booking. Contains the generated ticket numbers.
/// </summary>
public record ConfirmBookingResult(List<string> TicketNumbers);