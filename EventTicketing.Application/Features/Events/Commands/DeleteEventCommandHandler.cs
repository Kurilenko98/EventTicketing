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
    private readonly ICurrentUserService _currentUserService;

    public DeleteEventCommandHandler(IApplicationDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
    .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        if (ev.OrganizerId != _currentUserService.UserId && !_currentUserService.IsInRole(Roles.Admin))
            throw new UnauthorizedDomainException("You do not have permission to delete this event.");

        var hasBookings = await _context.Set<BookingItem>()
    .AnyAsync(bi => bi.TicketType != null && bi.TicketType.EventId == request.Id, cancellationToken);

        if (hasBookings)
            throw new BusinessRuleViolationException("Cannot delete an event that already has bookings.");

        ev.Delete();
        _context.Remove(ev);
        await _context.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}