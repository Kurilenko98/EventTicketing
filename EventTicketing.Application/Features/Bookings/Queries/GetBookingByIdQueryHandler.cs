using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public class GetBookingByIdQueryHandler : IRequestHandler<GetBookingByIdQuery, BookingDto>
    {
        private readonly IApplicationDbContext _context;

        public GetBookingByIdQueryHandler(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken cancellationToken)
        {
            var booking = await _context.Set<Booking>()
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .Include(b => b.Tickets)
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

            if (booking == null)
                throw new Exception("Booking not found");

            return new BookingDto(
                booking.Id,
                booking.Status.ToString(),
                booking.CreatedAt,
                booking.ExpiresAt,
                booking.Items.Select(i => new BookingItemDto(i.TicketType.Id, i.TicketType.Name, i.Quantity, i.TicketType.Price)).ToList(),
                booking.Tickets.Select(t => new TicketDto(t.TicketNumber, t.Status.ToString())).ToList()
            );
        }
    }
}