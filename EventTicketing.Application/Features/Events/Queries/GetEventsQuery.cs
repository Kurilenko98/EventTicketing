using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;

namespace EventTicketing.Application.Features.Events.Queries;

/// <summary>
/// Query to retrieve a paginated, filterable, and cacheable list of events.
/// </summary>
public record GetEventsQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    string? Location = null
) : ICachedQuery<PaginatedList<EventDto>>, IVersionedCacheKey
{
    /// <inheritdoc/>
    public string CacheKey => GetBaseCacheKey();

    /// <inheritdoc/>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);

    /// <summary>
    /// Cache bypass for filtered queries is intentional: filtered results are
    /// too granular and rarely repeated. Versioned cache applies only to
    /// unfiltered paginated listings.
    /// </summary>
    public bool BypassCache => HasFilters;

    private bool HasFilters =>
        !string.IsNullOrWhiteSpace(SearchTerm) ||
        FromDate.HasValue ||
        ToDate.HasValue ||
        !string.IsNullOrWhiteSpace(Location);

    /// <inheritdoc/>
    public string GetBaseCacheKey()
    {
        return $"events:list:{PageNumber}:{PageSize}";
    }

    /// <inheritdoc/>
    public string GetVersionKey()
    {
        return CacheConstants.EventsListVersionKey;
    }
}

/// <summary>
/// Summarized event information for list display.
/// </summary>
public record EventDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDto> TicketTypes);

/// <summary>
/// Summarized ticket type information within an event list.
/// </summary>
public record TicketTypeDto(Guid Id, string Name, decimal Price, int Remaining);