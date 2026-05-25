using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Options;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly IOptionsSnapshot<BookingOptions> _bookingOptions;
    private readonly ICurrentUserService _currentUserService;

    public CreateBookingCommandHandler(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        IOptionsSnapshot<BookingOptions> bookingOptions,
        ICurrentUserService currentUserService)
    {
        _context = context;
        _timeProvider = timeProvider;
        _bookingOptions = bookingOptions;
        _currentUserService = currentUserService;
    }

    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.GetRequiredUserId();

        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes.Where(tt => tt.Id == request.TicketTypeId))
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.EventId);

        ev.EnsureIsUpcoming(_timeProvider.GetUtcNow());

        var ticketType = ev.TicketTypes.FirstOrDefault();
        if (ticketType is null)
            throw new EntityNotFoundException(nameof(TicketType), request.TicketTypeId);

        if (!ticketType.TryReserve(request.Quantity))
            throw new BusinessRuleViolationException("Not enough tickets available");

        var reservationDuration = _bookingOptions.Value.ReservationDuration;
        var booking = new Booking(userId, _timeProvider.GetUtcNow(), reservationDuration);
        booking.AddItem(ticketType, request.Quantity);

        _context.Add(booking);
        await _context.SaveChangesAsync(cancellationToken);

        return new CreateBookingResult(booking.Id, booking.ExpiresAt);
    }
}