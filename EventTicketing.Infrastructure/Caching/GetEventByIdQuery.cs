using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;

namespace EventTicketing.Infrastructure.Caching;

public class GetEventByIdCacheTagProvider : ICacheTagProvider<GetEventByIdQuery>
{
    public string? GetTag(GetEventByIdQuery request) => $"events:{request.Id}";
}