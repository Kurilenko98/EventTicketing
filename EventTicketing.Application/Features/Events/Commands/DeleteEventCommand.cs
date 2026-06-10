using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Command to delete an event if it has no active bookings.
/// </summary>
public record DeleteEventCommand(
    Guid Id,
    string IdempotencyKey
) : IRequest<Unit>, IIdempotentCommand;