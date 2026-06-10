using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Handles the confirmation of a pending booking. Generates ticket numbers,
/// transitions the booking to Confirmed, and provides application-level
/// idempotency when the idempotent request record is missing.
/// </summary>
public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IBookingRepository _bookingRepo;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;
    private readonly ITicketNumberGenerator _ticketNumberGenerator;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public ConfirmBookingCommandHandler(
        IBookingRepository bookingRepo,
        IUnitOfWork uow,
        TimeProvider timeProvider,
        ITicketNumberGenerator ticketNumberGenerator,
        ICurrentUserService currentUserService)
    {
        _bookingRepo = bookingRepo;
        _uow = uow;
        _timeProvider = timeProvider;
        _ticketNumberGenerator = ticketNumberGenerator;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Executes the confirmation logic. If the booking is already confirmed,
    /// returns the existing ticket numbers without side effects (application-level
    /// idempotency fallback).
    /// </summary>
    public async Task<ConfirmBookingResult> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _bookingRepo.GetByIdWithItemsAsync(request.BookingId, cancellationToken);
        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        booking.EnsureCanBeManagedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        if (booking.Status == BookingStatus.Confirmed)
        {
            // Application-level idempotency fallback when the IdempotentRequests
            // record has expired or been cleaned up.
            var numbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(numbers);
        }

        var now = _timeProvider.GetUtcNow();
        int totalTickets = booking.Items.Sum(i => i.Quantity);
        var ticketNumbers = Enumerable.Range(0, totalTickets)
            .Select(_ => _ticketNumberGenerator.Generate())
            .ToList();

        booking.Confirm(now, ticketNumbers);

        // EF Core treats client-generated Guid-keyed entities in tracked navigation
        // collections as Modified. Explicit Add forces EntityState.Added.
        _bookingRepo.AddTickets(booking.Tickets);

        await _uow.SaveChangesAsync(cancellationToken);

        var confirmedTicketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
        return new ConfirmBookingResult(confirmedTicketNumbers);
    }
}