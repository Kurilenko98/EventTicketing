using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public record CreateEventCommand(
    Guid OrganizerId,
    string Title,
    string Description,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    List<TicketTypeInput> TicketTypes) : IRequest<Guid>;

public record TicketTypeInput(string Name, decimal Price, int Quantity) : ITicketTypeInput
{
    Guid? ITicketTypeInput.Id => null;
}