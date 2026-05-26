using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IBookingRepository _bookingRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;

    public CancelBookingCommandHandler(
        IBookingRepository bookingRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService)
    {
        _bookingRepo = bookingRepo;
        _uow = uow;
        _currentUserService = currentUserService;
    }

    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _bookingRepo.GetByIdWithItemsAsync(request.BookingId, cancellationToken);
        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        booking.EnsureCanBeManagedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        foreach (var item in booking.Items)
        {
            var tt = item.TicketType
                ?? throw new InvalidOperationException($"TicketType {item.TicketTypeId} was unexpectedly missing.");
            tt.Release(item.Quantity);
        }

        booking.Cancel();
        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}