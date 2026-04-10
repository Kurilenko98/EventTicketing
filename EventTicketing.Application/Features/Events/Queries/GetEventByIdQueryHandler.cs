using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Queries;

public class GetEventByIdQueryHandler : IRequestHandler<GetEventByIdQuery, EventDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetEventByIdQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<EventDetailDto> Handle(GetEventByIdQuery request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new KeyNotFoundException($"Event with ID {request.Id} not found.");

        return new EventDetailDto(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.StartDate,
            ev.EndDate,
            ev.Location,
            ev.TicketTypes.Select(tt => new TicketTypeDetailDto(tt.Id, tt.Name, tt.Price, tt.Quantity, tt.Remaining)).ToList()
        );
    }
}