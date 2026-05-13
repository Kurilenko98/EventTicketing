using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Search;

public class PostgreSqlEventSearchProvider : IEventSearchProvider
{
    public IQueryable<Event> FilterByTerm(IQueryable<Event> query, string? searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return query;

        var term = searchTerm.Trim();
        return query.Where(e =>
            EF.Property<NpgsqlTsVector>(e, "SearchVector")
                .Matches(EF.Functions.PlainToTsQuery("english", term)));
    }

    public IQueryable<Event> FilterByLocation(IQueryable<Event> query, string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
            return query;

        return query.Where(e => EF.Functions.ILike(e.Location, $"%{location}%"));
    }
}