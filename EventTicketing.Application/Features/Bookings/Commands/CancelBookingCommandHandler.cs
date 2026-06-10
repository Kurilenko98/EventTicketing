using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Domain.Services;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Handles the cancellation of a booking. Validates ownership/admin rights,
/// delegates to the domain service for inventory release, and persists changes.
/// </summary>
public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IBookingRepository _bookingRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBookingCancellationService _cancellationService;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public CancelBookingCommandHandler(
        IBookingRepository bookingRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService,
        IBookingCancellationService cancellationService)
    {
        _bookingRepo = bookingRepo;
        _uow = uow;
        _currentUserService = currentUserService;
        _cancellationService = cancellationService;
    }

    /// <summary>
    /// Executes the cancellation logic: loads the booking with its full graph,
    /// checks authorization, invokes <see cref="IBookingCancellationService.CancelBooking"/>,
    /// and saves the changes.
    /// </summary>
    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _bookingRepo.GetByIdWithItemsAsync(request.BookingId, cancellationToken);
        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        booking.EnsureCanBeManagedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        _cancellationService.CancelBooking(booking);

        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}