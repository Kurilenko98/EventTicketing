using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
    {
        private readonly IApplicationDbContext _context;

        public CancelBookingCommandHandler(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
        {
            var booking = await _context.Set<Booking>()
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

            if (booking == null)
                throw new Exception("Booking not found");

            booking.Cancel();

            await _context.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}