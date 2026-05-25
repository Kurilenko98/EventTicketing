using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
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
    private readonly ICurrentUserService _currentUserService;

    public ConfirmBookingCommandHandler(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        ITicketNumberGenerator ticketNumberGenerator,
        ICurrentUserService currentUserService)
    {
        _context = context;
        _timeProvider = timeProvider;
        _ticketNumberGenerator = ticketNumberGenerator;
        _currentUserService = currentUserService;
    }

    public async Task<ConfirmBookingResult> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _context.Set<Booking>()
            .Include(b => b.Items)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        booking.EnsureCanBeManagedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        if (booking.Status == BookingStatus.Confirmed)
        {
            var numbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(numbers);
        }

        var now = _timeProvider.GetUtcNow();
        int totalTickets = booking.Items.Sum(i => i.Quantity);
        var ticketNumbers = Enumerable.Range(0, totalTickets)
            .Select(_ => _ticketNumberGenerator.Generate())
            .ToList();

        booking.Confirm(now, ticketNumbers);

        // EF Core marks tickets with client-generated Guid keys as Modified instead of Added
        // when they are added to a tracked aggregate's navigation collection.
        // Explicit Add is required to force INSERT statements.
        foreach (var ticket in booking.Tickets)
        {
            _context.Add(ticket);
        }

        await _context.SaveChangesAsync(cancellationToken);

        var confirmedTicketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
        return new ConfirmBookingResult(confirmedTicketNumbers);
    }
}