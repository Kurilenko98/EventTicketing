using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public UpdateEventCommandHandler(IApplicationDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Event), request.Id);

        if (ev.OrganizerId != _currentUserService.UserId && !_currentUserService.IsInRole(Roles.Admin))
            throw new UnauthorizedDomainException("You do not have permission to update this event.");

        ev.UpdateDetails(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        var ticketTypeInfos = request.TicketTypes
            .Select(t => new TicketTypeInfo(t.Id, t.Name, t.Price, t.Quantity))
            .ToList();

        var toRemoveIds = ev.GetTicketTypeIdsToRemove(ticketTypeInfos);

        var hasBookings = toRemoveIds.Any() && await _context.Set<BookingItem>()
            .AnyAsync(bi => toRemoveIds.Contains(bi.TicketTypeId), cancellationToken);

        ev.UpdateTicketTypes(ticketTypeInfos, hasBookings);

        await _context.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}