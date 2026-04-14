using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;

    public ConfirmBookingCommandHandler(IApplicationDbContext context)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
    }

    public async Task<ConfirmBookingResult> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
    {
        return await _retryPolicy.ExecuteAsync(async (ct) =>
        {
            var booking = await _context.Set<Booking>()
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .Include(b => b.Tickets)
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, ct);

            if (booking == null)
                throw new Exception("Booking not found");
            if (booking.UserId != request.UserId)
                throw new UnauthorizedAccessException("You are not the owner of this booking.");

            if (booking.Status == BookingStatus.Confirmed)
                return new ConfirmBookingResult(booking.Tickets.Select(t => t.TicketNumber).ToList());

            booking.Confirm();

            // Явно указываем, что бронирование изменено (на случай, если EF не отследил изменение Status)
            _context.Entry(booking).State = EntityState.Modified;

            // Добавляем билеты в контекст как новые сущности
            foreach (var ticket in booking.Tickets)
            {
                _context.Set<Ticket>().Add(ticket);
            }

            await _context.SaveChangesAsync(ct);

            var ticketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(ticketNumbers);
        }, cancellationToken);
    }

}