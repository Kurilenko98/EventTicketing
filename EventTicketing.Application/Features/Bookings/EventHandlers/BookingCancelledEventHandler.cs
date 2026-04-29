using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.EventHandlers;

public class BookingCancelledEventHandler : INotificationHandler<BookingCancelledEvent>
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;

    public BookingCancelledEventHandler(IApplicationDbContext context, IMediator mediator) { _context = context; _mediator = mediator; }

    public async Task Handle(BookingCancelledEvent notification, CancellationToken cancellationToken)
    {
        var itemGroups = notification.Items
            .GroupBy(i => i.TicketTypeId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        var ticketTypes = await _context.Set<TicketType>()
            .Where(tt => itemGroups.Keys.Contains(tt.Id))
            .ToListAsync(cancellationToken);

        foreach (var ticketType in ticketTypes)
        {
            if (itemGroups.TryGetValue(ticketType.Id, out var quantity))
            {
                ticketType.Release(quantity);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        var eventIds = ticketTypes.Select(tt => tt.EventId).Distinct();
        foreach (var eventId in eventIds)
        {
            await _mediator.Publish(new EventCapacityChangedEvent(eventId), cancellationToken);
        }

    }
}