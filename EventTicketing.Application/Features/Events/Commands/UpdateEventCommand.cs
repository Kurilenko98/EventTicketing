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
    List<TicketTypeUpdateInput> TicketTypes) : IRequest<Unit>, IIdempotentCommand;

public record TicketTypeUpdateInput(Guid? Id, string Name, decimal Price, int Quantity);