// EventTicketing.Infrastructure/Queries/GetEventsQueryHandler.cs
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Infrastructure.Extensions;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

public class GetEventsQueryHandler : IRequestHandler<GetEventsQuery, PaginatedList<EventDto>>
{
    private readonly AppDbContext _context;
    public GetEventsQueryHandler(AppDbContext context) => _context = context ?? throw new ArgumentNullException(nameof(context));

    public async Task<PaginatedList<EventDto>> Handle(GetEventsQuery request, CancellationToken ct)
    {
        var query = _context.Events
            .AsNoTracking()
            .OrderBy(e => e.StartDate)
            .AsQueryable();

        var projected = query.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartDate,
            e.EndDate,
            e.Location,
            e.TicketTypes.Select(tt => new TicketTypeDto(tt.Id, tt.Name, tt.Price, tt.Remaining)).ToList()
        ));

        return await projected.ToPaginatedListAsync(request.PageNumber, request.PageSize, ct);
    }
}