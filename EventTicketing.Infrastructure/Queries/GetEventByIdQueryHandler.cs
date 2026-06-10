using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

/// <summary>
/// Handles the <see cref="GetEventByIdQuery"/> by projecting the event details
/// directly from the database.
/// </summary>
public class GetEventByIdQueryHandler : IRequestHandler<GetEventByIdQuery, EventDetailDto>
{
    private readonly AppDbContext _context;

    /// <summary>
    /// Initializes a new instance with the database context.
    /// </summary>
    public GetEventByIdQueryHandler(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc/>
    public async Task<EventDetailDto> Handle(GetEventByIdQuery request, CancellationToken ct)
    {
        var result = await _context.Events
            .AsNoTracking()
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
            .FirstOrDefaultAsync(ct);

        return result ?? throw new EntityNotFoundException(nameof(Event), request.Id);
    }
}