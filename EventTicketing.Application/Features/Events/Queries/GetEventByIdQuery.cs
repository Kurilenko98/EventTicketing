using EventTicketing.Application.Common.Interfaces;

namespace EventTicketing.Application.Features.Events.Queries;

/// <summary>
/// Query to retrieve detailed information about a single event, including its
/// ticket types and remaining quantities. Result is cached.
/// </summary>
public record GetEventByIdQuery(Guid Id) : ICachedQuery<EventDetailDto>
{
    /// <inheritdoc/>
    public string CacheKey => $"events:detail:{Id}";

    /// <inheritdoc/>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc/>
    public bool BypassCache => false;
}

/// <summary>
/// Detailed event information returned to the client.
/// </summary>
public record EventDetailDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDetailDto> TicketTypes);

/// <summary>
/// Detailed ticket type information within an event.
/// </summary>
public record TicketTypeDetailDto(Guid Id, string Name, decimal Price, int Quantity, int Remaining);