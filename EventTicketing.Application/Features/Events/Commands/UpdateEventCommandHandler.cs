using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;

    public UpdateEventCommandHandler(IApplicationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.UpdateDetails(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        _context.Set<TicketType>().RemoveRange(ev.TicketTypes);

        foreach (var ttInput in request.TicketTypes)
        {
            var ticketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
            _context.Set<TicketType>().Add(ticketType);
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{request.Id}", cancellationToken);
        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
    }
}