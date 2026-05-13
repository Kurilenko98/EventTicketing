using EventTicketing.Domain.Entities;

namespace EventTicketing.Application.Common.Interfaces;

public interface IEventSearchProvider
{
    IQueryable<Event> FilterByTerm(IQueryable<Event> query, string? searchTerm);
    IQueryable<Event> FilterByLocation(IQueryable<Event> query, string? location);
}