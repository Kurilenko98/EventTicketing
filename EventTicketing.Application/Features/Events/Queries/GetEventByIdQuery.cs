using MediatR;

namespace EventTicketing.Application.Features.Events.Queries;

public record GetEventByIdQuery(Guid Id) : IRequest<EventDetailDto>;

public record EventDetailDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDetailDto> TicketTypes);

public record TicketTypeDetailDto(Guid Id, string Name, decimal Price, int Quantity, int Remaining);