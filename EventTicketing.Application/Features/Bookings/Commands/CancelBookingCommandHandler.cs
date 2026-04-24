using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;
    private readonly TimeProvider _timeProvider;

    public CancelBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
        _timeProvider = timeProvider;
    }

    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        await _retryPolicy.ExecuteAsync(async (ct) =>
        {
            var booking = await _context.Set<Booking>()
                                .Include(b => b.Items)
                                .ThenInclude(i => i.TicketType)
                                .FirstOrDefaultAsync(b => b.Id == request.BookingId, ct);

            if (booking == null)
                throw new EntityNotFoundException(nameof(Booking), request.BookingId);

            if (booking.UserId != request.UserId)
                throw new UnauthorizedDomainException("You are not the owner of this booking.");

            booking.Cancel(_timeProvider);

            // Явно помечаем все затронутые TicketType как изменённые
            foreach (var item in booking.Items)
            {
                _context.Entry(item.TicketType).State = EntityState.Modified;
            }

            await _context.SaveChangesAsync(ct);
        }, cancellationToken);

        return Unit.Value;
    }
}