using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Extensions;
using MediatR;

namespace EventTicketing.Infrastructure.Queries;

public class GetEventsQueryHandler : IRequestHandler<GetEventsQuery, PaginatedList<EventDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IEventSearchProvider _searchProvider;

    public GetEventsQueryHandler(IReadDbContext readDb, IEventSearchProvider searchProvider)
    {
        _readDb = readDb;
        _searchProvider = searchProvider;
    }

    public async Task<PaginatedList<EventDto>> Handle(GetEventsQuery request, CancellationToken cancellationToken)
    {
        var query = _readDb.Set<Event>();

        query = _searchProvider.FilterByTerm(query, request.SearchTerm);
        query = _searchProvider.FilterByLocation(query, request.Location);

        if (request.FromDate.HasValue)
            query = query.Where(e => e.StartDate >= request.FromDate.Value);
        if (request.ToDate.HasValue)
            query = query.Where(e => e.StartDate <= request.ToDate.Value);

        query = query.OrderBy(e => e.StartDate);

        var projectedQuery = query.Select(e => new EventDto(
            e.Id, e.Title, e.Description, e.StartDate, e.EndDate, e.Location,
            e.TicketTypes.Select(tt => new TicketTypeDto(tt.Id, tt.Name, tt.Price, tt.Remaining)).ToList()
        ));

        return await projectedQuery.ToPaginatedListAsync(request.PageNumber, request.PageSize, cancellationToken);
    }
}