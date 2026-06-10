using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Command to update an existing event and its ticket types.
/// </summary>
public record UpdateEventCommand(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeCommandInput> TicketTypes,
    string IdempotencyKey
) : IRequest<Unit>, IIdempotentCommand;

/// <summary>
/// Input model for a ticket type within an event update command.
/// The <see cref="Id"/> property is <c>null</c> for new ticket types.
/// </summary>
public record TicketTypeCommandInput(Guid? Id, string Name, decimal Price, int Quantity);