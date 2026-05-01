using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand, Unit>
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

    public async Task<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        if (ev.OrganizerId != _currentUserService.UserId && !_currentUserService.IsInRole(Roles.Admin))
            throw new UnauthorizedDomainException("You do not have permission to update this event.");

        ev.UpdateDetails(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        // Smart Upsert типов билетов
        var inputIds = request.TicketTypes
            .Where(t => t.Id.HasValue)
            .Select(t => t.Id!.Value)
            .ToHashSet();

        // Удаляем типы, которых нет в запросе
        var toRemove = ev.TicketTypes.Where(tt => !inputIds.Contains(tt.Id)).ToList();

        if (toRemove.Any())
        {
            var idsToRemove = toRemove.Select(tt => tt.Id).ToList();
            var hasBookings = await _context.Set<BookingItem>()
                .AnyAsync(bi => idsToRemove.Contains(bi.TicketTypeId), cancellationToken);

            if (hasBookings)
                throw new BusinessRuleViolationException(
                    "Cannot delete ticket types that have existing bookings. Consider updating them instead.");

            _context.Set<TicketType>().RemoveRange(toRemove);
        }

        foreach (var ttInput in request.TicketTypes)
        {
            if (ttInput.Id.HasValue)
            {
                var existing = ev.TicketTypes.FirstOrDefault(t => t.Id == ttInput.Id.Value);
                if (existing != null)
                {
                    existing.Update(ttInput.Name, ttInput.Price, ttInput.Quantity);
                }
                else
                {
                    throw new EntityNotFoundException(nameof(TicketType), ttInput.Id.Value);
                }
            }
            else
            {
                var newTicketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
                _context.Set<TicketType>().Add(newTicketType);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{request.Id}", cancellationToken);
        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
        return Unit.Value;
    }
}