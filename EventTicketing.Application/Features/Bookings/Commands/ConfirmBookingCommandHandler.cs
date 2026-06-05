using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IBookingRepository _bookingRepo;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;
    private readonly ITicketNumberGenerator _ticketNumberGenerator;
    private readonly ICurrentUserService _currentUserService;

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
            // Страховочный рубеж аппликативной идемпотентности.
            // Срабатывает только если запись в IdempotentRequests была истечена/удалена
            // (IdempotentTransactionBehavior обработал бы это раньше при наличии ключа).
            // Намеренно не вызываем booking.Confirm(), не генерируем доменные события,
            // не вызываем SaveChangesAsync — чистый read-only путь.
            var numbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(numbers);
        }

        var now = _timeProvider.GetUtcNow();
        int totalTickets = booking.Items.Sum(i => i.Quantity);
        var ticketNumbers = Enumerable.Range(0, totalTickets)
            .Select(_ => _ticketNumberGenerator.Generate())
            .ToList();

        booking.Confirm(now, ticketNumbers);

        // EF Core treats client-generated Guid-keyed entities in tracked navigation collections
        // as Modified (not Added). Explicit Add forces EntityState.Added → INSERT.
        _bookingRepo.AddTickets(booking.Tickets);

        await _uow.SaveChangesAsync(cancellationToken);

        var confirmedTicketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
        return new ConfirmBookingResult(confirmedTicketNumbers);
    }
}