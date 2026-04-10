using MediatR;
using EventTicketing.Application.Common.Models;

namespace EventTicketing.Application.Features.Events.Queries;

public record GetEventsQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null,
    string? Location = null) : IRequest<PaginatedList<EventDto>>;

public record EventDto(
    Guid Id,
    string Title,
    string Description,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    List<TicketTypeDto> TicketTypes);

public record TicketTypeDto(Guid Id, string Name, decimal Price, int Remaining);