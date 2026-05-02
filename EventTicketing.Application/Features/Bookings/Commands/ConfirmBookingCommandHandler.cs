using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public ConfirmBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<ConfirmBookingResult> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _context.Set<Booking>()
            .Include(b => b.Items)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        if (booking.UserId != request.UserId)
            throw new UnauthorizedDomainException("You are not the owner of this booking.");

        if (booking.Status == BookingStatus.Confirmed)
        {
            var numbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(numbers);
        }

        var ticketTypeIds = booking.Items
            .Select(i => i.TicketTypeId)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        await _context.Set<TicketType>()
            .FromSqlRaw(@"SELECT ""Id"", ""Name"", ""Price"", ""Quantity"", ""Remaining"", ""EventId"", xmin 
                          FROM public.""TicketTypes"" WHERE ""Id"" = ANY(@ids) FOR UPDATE",
                new NpgsqlParameter("ids", ticketTypeIds))
            .LoadAsync(cancellationToken);

        booking.Confirm(_timeProvider);

        foreach (var ticket in booking.Tickets)
            _context.Set<Ticket>().Add(ticket);

        await _context.SaveChangesAsync(cancellationToken);

        var confirmedTicketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
        return new ConfirmBookingResult(confirmedTicketNumbers);
    }
}