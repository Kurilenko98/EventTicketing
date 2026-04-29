using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Commands;

public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly TimeProvider _timeProvider;

    public CreateEventCommandHandler(
        IApplicationDbContext context,
        ICacheService cacheService,
        TimeProvider timeProvider)
    {
        _context = context;
        _cacheService = cacheService;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        if (request.OrganizerId == Guid.Empty)
            throw new ArgumentException("OrganizerId is required.");

        var ev = new Event(
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location,
            request.OrganizerId,
            _timeProvider.GetUtcNow().UtcDateTime);

        foreach (var ttInput in request.TicketTypes)
        {
            var ticketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
            ev.TicketTypes.Add(ticketType);
        }
        // Не нужно добавлять ticketType в контекст отдельно – EF добавит вместе с Event
        _context.Set<Event>().Add(ev);
        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);

        return ev.Id;
    }
}