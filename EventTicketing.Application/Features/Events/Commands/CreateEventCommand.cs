using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public record CreateEventCommand(
    Guid OrganizerId,
    string Title,
    string Description,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes) : IRequest<Guid>, IIdempotentCommand<Guid>;

public record TicketTypeInput(string Name, decimal Price, int Quantity);