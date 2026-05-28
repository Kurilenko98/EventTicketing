using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

public class GetEventByIdQueryHandler : IRequestHandler<GetEventByIdQuery, EventDetailDto>
{
    private readonly IReadDbContext _readDb;

    public GetEventByIdQueryHandler(IReadDbContext readDb) => _readDb = readDb;

    public async Task<EventDetailDto> Handle(GetEventByIdQuery request, CancellationToken cancellationToken)
    {
        var eventDto = await _readDb.Set<Event>()
            .Where(e => e.Id == request.Id)
            .Select(e => new EventDetailDto(
                e.Id,
                e.Title,
                e.Description,
                e.StartDate,
                e.EndDate,
                e.Location,
                e.TicketTypes.Select(tt => new TicketTypeDetailDto(tt.Id, tt.Name, tt.Price, tt.Quantity, tt.Remaining)).ToList()
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (eventDto == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        return eventDto;
    }
}