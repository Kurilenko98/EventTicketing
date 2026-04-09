using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;

    public CreateBookingCommandHandler(IApplicationDbContext context)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
    }

    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        return await _retryPolicy.ExecuteAsync(async (ct) =>
        {
            var ticketType = await _context.Set<TicketType>()
                .FirstOrDefaultAsync(tt => tt.Id == request.TicketTypeId && tt.EventId == request.EventId, ct);

            if (ticketType == null)
                throw new Exception("Ticket type not found");

            if (!ticketType.TryReserve(request.Quantity))
                throw new Exception("Not enough tickets available");

            var expiresAt = DateTime.UtcNow.AddMinutes(10);
            var booking = new Booking(request.UserId, expiresAt);
            booking.AddItem(request.TicketTypeId, request.Quantity);

            _context.Set<Booking>().Add(booking);
            await _context.SaveChangesAsync(ct);

            return new CreateBookingResult(booking.Id, expiresAt);
        }, cancellationToken);
    }
}