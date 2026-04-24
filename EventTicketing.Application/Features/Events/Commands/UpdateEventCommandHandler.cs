using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly ICurrentUserService _currentUserService;

    public UpdateEventCommandHandler(
        IApplicationDbContext context,
        ICacheService cacheService,
        ICurrentUserService currentUserService)
    {
        _context = context;
        _cacheService = cacheService;
        _currentUserService = currentUserService;
    }

    public async Task Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        // Проверка прав: только организатор или администратор
        if (ev.OrganizerId != _currentUserService.UserId && !_currentUserService.IsInRole(Roles.Admin))
            throw new UnauthorizedDomainException("You do not have permission to update this event.");

        ev.UpdateDetails(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        // Проверяем, существуют ли бронирования для этого мероприятия
        var hasBookings = await _context.Set<BookingItem>()
            .AnyAsync(bi => bi.TicketType.EventId == request.Id, cancellationToken);

        if (hasBookings)
        {
            throw new BusinessRuleViolationException("Cannot modify ticket types for an event that already has bookings.");
        }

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