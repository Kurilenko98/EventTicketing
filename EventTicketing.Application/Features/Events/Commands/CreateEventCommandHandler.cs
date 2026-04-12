using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Commands;

public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;

    public CreateEventCommandHandler(IApplicationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = new Event(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        foreach (var ttInput in request.TicketTypes)
        {
            var ticketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
            _context.Set<TicketType>().Add(ticketType);
        }

        _context.Set<Event>().Add(ev);
        await _context.SaveChangesAsync(cancellationToken);

        // Инвалидация кэша списков мероприятий
        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);

        return ev.Id;
    }
}