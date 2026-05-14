using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public class GetUserBookingsQueryHandler : IRequestHandler<GetUserBookingsQuery, List<BookingSummaryDto>>
    {
        private readonly IApplicationDbContext _context;

        public GetUserBookingsQueryHandler(IApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<BookingSummaryDto>> Handle(GetUserBookingsQuery request, CancellationToken cancellationToken)
        {
            var bookings = await _context.Query<Booking>()
                .Where(b => b.UserId == request.UserId)
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync(cancellationToken);

            return bookings.Select(b => new BookingSummaryDto(
                b.Id,
                b.Status.ToString(),
                b.CreatedAt,
                b.ExpiresAt,
                b.Items.Sum(i => i.Quantity),
                b.Items.Sum(i => i.Quantity * (i.TicketType?.Price ?? 0))
            )).ToList();
        }
    }
}