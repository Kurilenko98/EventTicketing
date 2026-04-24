using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Commands;

public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly ICurrentUserService _currentUserService;
    private readonly TimeProvider _timeProvider;

    public CreateEventCommandHandler(
        IApplicationDbContext context,
        ICacheService cacheService,
        ICurrentUserService currentUserService,
        TimeProvider timeProvider)
    {
        _context = context;
        _cacheService = cacheService;
        _currentUserService = currentUserService;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var organizerId = _currentUserService.UserId;
        if (organizerId == Guid.Empty)
            throw new UnauthorizedAccessException("User is not authenticated.");

        var ev = new Event(
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location,
            organizerId,
            _timeProvider.GetUtcNow().UtcDateTime);

        foreach (var ttInput in request.TicketTypes)
        {
            var ticketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
            _context.Set<TicketType>().Add(ticketType);
        }

        _context.Set<Event>().Add(ev);
        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);

        return ev.Id;
    }
}