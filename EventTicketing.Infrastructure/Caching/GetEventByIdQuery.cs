using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;

namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// Provides the cache tag for <see cref="GetEventByIdQuery"/> so that the
/// event-specific cache entries can be invalidated when the event changes.
/// </summary>
public class GetEventByIdCacheTagProvider : ICacheTagProvider<GetEventByIdQuery>
{
    /// <inheritdoc/>
    public string? GetTag(GetEventByIdQuery request) => $"events:{request.Id}";
}