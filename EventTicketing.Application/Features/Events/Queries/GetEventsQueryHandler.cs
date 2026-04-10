using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Queries;

public class GetEventsQueryHandler : IRequestHandler<GetEventsQuery, PaginatedList<EventDto>>
{
    private readonly IApplicationDbContext _context;

    public GetEventsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PaginatedList<EventDto>> Handle(GetEventsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .AsNoTracking()
            .AsQueryable();

        // Применяем фильтры
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.ToLower();
            query = query.Where(e => e.Title.ToLower().Contains(term) ||
                                     e.Description.ToLower().Contains(term));
        }

        if (request.FromDate.HasValue)
            query = query.Where(e => e.StartDate >= request.FromDate.Value);
        if (request.ToDate.HasValue)
            query = query.Where(e => e.StartDate <= request.ToDate.Value);
        if (!string.IsNullOrWhiteSpace(request.Location))
        {
            var location = request.Location.ToLower();
            query = query.Where(e => e.Location.ToLower().Contains(location));
        }


        query = query.OrderBy(e => e.StartDate);

        var projectedQuery = query.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartDate,
            e.EndDate,
            e.Location,
            e.TicketTypes.Select(tt => new TicketTypeDto(tt.Id, tt.Name, tt.Price, tt.Remaining)).ToList()
        ));

        return await PaginatedList<EventDto>.CreateAsync(projectedQuery, request.PageNumber, request.PageSize);
    }
}