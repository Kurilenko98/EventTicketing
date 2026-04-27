using MediatR;
using EventTicketing.Application.Common.Models;

namespace EventTicketing.Application.Features.Events.Queries;

public record GetEventsQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string? Location = null) : IRequest<PaginatedList<EventDto>>;

public record EventDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDto> TicketTypes);

public record TicketTypeDto(Guid Id, string Name, decimal Price, int Remaining);