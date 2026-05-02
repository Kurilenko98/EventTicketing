using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;

    public CancelBookingCommandHandler(IApplicationDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _context.Set<Booking>()
            .Include(b => b.Items)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        if (booking.UserId != request.UserId)
            throw new UnauthorizedDomainException("You are not the owner of this booking.");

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

        booking.Cancel();

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var eventId in ticketTypes.Values.Select(tt => tt.EventId).Distinct())
            await _mediator.Publish(new EventCapacityChangedEvent(eventId), cancellationToken);

        return Unit.Value;
    }
}