using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public class ConfirmBookingCommandHandler : IRequestHandler<ConfirmBookingCommand, ConfirmBookingResult>
    {
        private readonly IApplicationDbContext _context;

        public ConfirmBookingCommandHandler(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<ConfirmBookingResult> Handle(ConfirmBookingCommand request, CancellationToken cancellationToken)
        {
            var booking = await _context.Set<Booking>()
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

            if (booking == null)
                throw new Exception("Booking not found");

            booking.Confirm();

            await _context.SaveChangesAsync(cancellationToken);

            var ticketNumbers = booking.Tickets.Select(t => t.TicketNumber).ToList();
            return new ConfirmBookingResult(ticketNumbers);
        }
    }
}