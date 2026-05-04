using EventTicketing.Application.Common.Interfaces;
using MediatR;

namespace EventTicketing.Application.Features.Events.Queries;

public record GetEventByIdQuery(Guid Id) : ICachedQuery<EventDetailDto>
{
    public string CacheKey => $"events:detail:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    public bool BypassCache => false;
}


public record EventDetailDto(
    Guid Id,
    string Title,
    string Description,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    string Location,
    List<TicketTypeDetailDto> TicketTypes);

public record TicketTypeDetailDto(Guid Id, string Name, decimal Price, int Quantity, int Remaining);