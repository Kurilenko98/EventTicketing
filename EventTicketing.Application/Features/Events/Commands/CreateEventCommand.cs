using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public record CreateEventCommand(
    Guid OrganizerId,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes) : IRequest<Guid>;

// Application/Features/Events/Commands/CreateEventCommand.cs
public record TicketTypeInput(string Name, decimal Price, int Quantity);