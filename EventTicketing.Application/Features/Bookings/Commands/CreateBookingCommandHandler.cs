using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Application.Common.Options;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Options;

namespace EventTicketing.Application.Features.Bookings.Commands;

/// <summary>
/// Handles the creation of a new booking (ticket reservation). Validates
/// event availability, reserves capacity, and returns the booking ID with
/// its expiration time.
/// </summary>
public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IEventRepository _eventRepo;
    private readonly IBookingRepository _bookingRepo;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;
    private readonly IOptionsSnapshot<BookingOptions> _bookingOptions;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public CreateBookingCommandHandler(
        IEventRepository eventRepo,
        IBookingRepository bookingRepo,
        IUnitOfWork uow,
        TimeProvider timeProvider,
        IOptionsSnapshot<BookingOptions> bookingOptions,
        ICurrentUserService currentUserService)
    {
        _eventRepo = eventRepo;
        _bookingRepo = bookingRepo;
        _uow = uow;
        _timeProvider = timeProvider;
        _bookingOptions = bookingOptions;
        _currentUserService = currentUserService;
    }

    /// <summary>
    /// Executes the booking creation logic: loads the event, checks that it
    /// hasn't started, finds the ticket type, reserves the requested quantity,
    /// creates a <see cref="Booking"/>, and persists it.
    /// </summary>
    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.GetRequiredUserId();

        var ev = await _eventRepo.GetByIdWithTicketTypesAsync(request.EventId, cancellationToken);
        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.EventId);

        ev.EnsureIsUpcoming(_timeProvider.GetUtcNow());

        var ticketType = ev.TicketTypes.FirstOrDefault(tt => tt.Id == request.TicketTypeId);
        if (ticketType is null)
            throw new EntityNotFoundException(nameof(TicketType), request.TicketTypeId);

        if (!ticketType.TryReserve(request.Quantity))
            throw new BusinessRuleViolationException("Not enough tickets available");

        var reservationDuration = _bookingOptions.Value.ReservationDuration;
        var booking = new Booking(userId, _timeProvider.GetUtcNow(), reservationDuration);
        booking.AddItem(ticketType, request.Quantity);

        _bookingRepo.Add(booking);
        await _uow.SaveChangesAsync(cancellationToken);

        return new CreateBookingResult(booking.Id, booking.ExpiresAt);
    }
}