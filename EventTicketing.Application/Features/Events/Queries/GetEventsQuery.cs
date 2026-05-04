using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using MediatR;

namespace EventTicketing.Application.Features.Events.Queries;

public record GetEventsQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string? Location = null
) : ICachedQuery<PaginatedList<EventDto>>
{
    private bool HasFilters =>
        !string.IsNullOrWhiteSpace(SearchTerm) ||
        FromDate.HasValue ||
        ToDate.HasValue ||
        !string.IsNullOrWhiteSpace(Location);

    public string CacheKey => $"events:list:{PageNumber}:{PageSize}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
    public bool BypassCache => HasFilters;
}


public record EventDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDto> TicketTypes);

public record TicketTypeDto(Guid Id, string Name, decimal Price, int Remaining);