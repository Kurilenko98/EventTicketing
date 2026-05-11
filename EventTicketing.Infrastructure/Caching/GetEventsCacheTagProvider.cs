using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;

namespace EventTicketing.Infrastructure.Caching;

public class GetEventsCacheTagProvider : ICacheTagProvider<GetEventsQuery>
{
    public string? GetTag(GetEventsQuery request) => CacheConstants.EventsListTag;
}