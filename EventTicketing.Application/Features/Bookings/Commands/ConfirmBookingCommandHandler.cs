using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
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
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, ct);

            if (booking == null)
                throw new Exception("Booking not found");
            if (booking.UserId != request.UserId)
                throw new UnauthorizedAccessException("You are not the owner of this booking.");

            booking.Confirm();
            await _context.SaveChangesAsync(ct);

            var ticketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(ticketNumbers);
        }, cancellationToken);
    }
}