using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Command to create a new event with its ticket types.
/// </summary>
public record CreateEventCommand(
    Guid OrganizerId,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes,
    string IdempotencyKey
) : IRequest<Guid>, IIdempotentCommand<Guid>;

/// <summary>
/// Input model for a ticket type within an event creation command.
/// </summary>
public record TicketTypeInput(string Name, decimal Price, int Quantity);