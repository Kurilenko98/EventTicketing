using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public record UpdateEventCommand(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeCommandInput> TicketTypes) : IRequest<Unit>, IConcurrentCommand;

public record TicketTypeCommandInput(Guid? Id, string Name, decimal Price, int Quantity);