using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Commands;

public class DeleteEventCommandHandler : IRequestHandler<DeleteEventCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly ICurrentUserService _currentUserService;

    public DeleteEventCommandHandler(
        IApplicationDbContext context,
        ICacheService cacheService,
        ICurrentUserService currentUserService)
    {
        _context = context;
        _cacheService = cacheService;
        _currentUserService = currentUserService;
    }

    public async Task<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
    .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        // Проверка прав
        if (ev.OrganizerId != _currentUserService.UserId && !_currentUserService.IsInRole(Roles.Admin))
            throw new UnauthorizedDomainException("You do not have permission to delete this event.");

        // Проверяем, есть ли бронирования для этого мероприятия
        var hasBookings = await _context.Set<BookingItem>()
            .AnyAsync(bi => bi.TicketType.EventId == request.Id, cancellationToken);

        if (hasBookings)
        {
            throw new BusinessRuleViolationException("Cannot delete an event that already has bookings.");
        }

        _context.Set<Event>().Remove(ev);
        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{request.Id}", cancellationToken);
        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
        return Unit.Value;
    }
}