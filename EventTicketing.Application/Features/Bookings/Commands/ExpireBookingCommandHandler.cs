using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ExpireBookingCommandHandler : IRequestHandler<ExpireBookingCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;

    public ExpireBookingCommandHandler(IApplicationDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task Handle(ExpireBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _context.Set<Booking>()
            .Include(b => b.Items)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        if (booking.Status != BookingStatus.Pending)
            return; // или бросить исключение, но идемпотентность не помешает

        var ticketTypeIds = booking.Items
            .Select(i => i.TicketTypeId)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        var ticketTypes = await _context.Set<TicketType>()
            .FromSqlRaw(@"SELECT ""Id"", ""Name"", ""Price"", ""Quantity"", ""Remaining"", ""EventId"", xmin 
                          FROM public.""TicketTypes"" WHERE ""Id"" = ANY(@ids) FOR UPDATE",
                new NpgsqlParameter("ids", ticketTypeIds))
            .ToDictionaryAsync(tt => tt.Id, cancellationToken);

        foreach (var item in booking.Items)
        {
            if (!ticketTypes.TryGetValue(item.TicketTypeId, out var tt))
                throw new InvalidOperationException($"TicketType {item.TicketTypeId} was unexpectedly removed.");
            tt.Release(item.Quantity);
        }

        booking.Expire();

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var eventId in ticketTypes.Values.Select(tt => tt.EventId).Distinct())
            await _mediator.Publish(new EventCapacityChangedEvent(eventId), cancellationToken);
    }
}