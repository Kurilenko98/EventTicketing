using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ITicketNumberGenerator _ticketNumberGenerator;

    public ConfirmBookingCommandHandler(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        ITicketNumberGenerator ticketNumberGenerator)
    {
        _context = context;
        _timeProvider = timeProvider;
        _ticketNumberGenerator = ticketNumberGenerator;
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

        var now = _timeProvider.GetUtcNow();
        int totalTickets = booking.Items.Sum(i => i.Quantity);
        var ticketNumbers = Enumerable
            .Range(0, totalTickets)
            .Select(_ => _ticketNumberGenerator.Generate())
            .ToList();

        booking.Confirm(now, ticketNumbers);

        // EF Core marks tickets created inside the domain aggregate with a client-generated
        // (non-default) Guid as Modified rather than Added. Without explicit Add, EF generates
        // UPDATE statements for non-existent rows, causing DbUpdateConcurrencyException.
        foreach (var ticket in booking.Tickets)
        {
            _context.Add(ticket);
        }

        await _context.SaveChangesAsync(cancellationToken);

        var confirmedTicketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
        return new ConfirmBookingResult(confirmedTicketNumbers);
    }
}