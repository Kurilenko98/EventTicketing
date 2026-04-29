using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.EventHandlers;

public class BookingExpiredEventHandler : INotificationHandler<BookingExpiredEvent>
{
    private readonly IApplicationDbContext _context;

    public BookingExpiredEventHandler(IApplicationDbContext context) => _context = context;

    public async Task Handle(BookingExpiredEvent notification, CancellationToken cancellationToken)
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
    }
}