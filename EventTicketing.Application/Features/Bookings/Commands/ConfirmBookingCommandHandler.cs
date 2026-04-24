using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Application.Events;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Domain.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;
using System.Text.Json;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;
    private readonly TimeProvider _timeProvider;

    public ConfirmBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
        _timeProvider = timeProvider;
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
                throw new EntityNotFoundException(nameof(Booking), request.BookingId);

            if (booking.UserId != request.UserId)
                throw new UnauthorizedDomainException("You are not the owner of this booking.");

            if (booking.Status == BookingStatus.Confirmed)
                return new ConfirmBookingResult(booking.Tickets.Select(t => t.TicketNumber).ToList());

            booking.Confirm(_timeProvider);

            _context.Entry(booking).State = EntityState.Modified;
            foreach (var ticket in booking.Tickets)
            {
                _context.Set<Ticket>().Add(ticket);
            }

            // === Outbox: добавляем событие BookingConfirmedEvent ===
            var @event = new BookingConfirmedEvent(
                booking.Id,
                booking.UserId,
                booking.Tickets.Select(t => t.Id).ToList());
            var outboxMessage = new OutboxMessage(
                typeof(BookingConfirmedEvent).FullName!,
                JsonSerializer.Serialize(@event));
            _context.Set<OutboxMessage>().Add(outboxMessage);
            // =====================================================

            await _context.SaveChangesAsync(ct);

            var ticketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(ticketNumbers);
        }, cancellationToken);
    }
}