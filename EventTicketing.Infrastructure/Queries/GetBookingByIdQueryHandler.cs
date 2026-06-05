using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

public sealed class GetBookingByIdQueryHandler : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    private readonly AppDbContext _context;

    public GetBookingByIdQueryHandler(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken ct)
    {
        var booking = await _context.Bookings
            .Where(b => b.Id == request.BookingId &&
                        (b.UserId == request.RequestingUserId || request.IsAdmin))
            .Select(b => new BookingDto(
                b.Id,
                b.Status.ToString(),
                b.CreatedAt,
                b.ExpiresAt,
                b.Items.Select(i => new BookingItemDto(
                    i.TicketTypeId,
                    i.TicketTypeNameAtBooking,
                    i.Quantity,
                    i.PriceAtBooking
                )).ToList(),
                b.Tickets.Select(t => new TicketDto(t.TicketNumber, t.Status.ToString())).ToList()
            ))
            .FirstOrDefaultAsync(ct);

        return booking ?? throw new EntityNotFoundException(nameof(Booking), request.BookingId);
    }
}