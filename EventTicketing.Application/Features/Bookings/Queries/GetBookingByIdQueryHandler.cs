using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Queries;

public class GetBookingByIdQueryHandler : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public GetBookingByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken cancellationToken)
    {
        var booking = await _context.Query<Booking>()
            .Include(b => b.Items)
                .ThenInclude(i => i.TicketType)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        var currentUserId = _currentUserService.GetRequiredUserId();
        var isAdmin = _currentUserService.IsInRole(Roles.Admin);

        // Унификация отказа: нет в БД или нет прав → 404
        if (booking == null || (booking.UserId != currentUserId && !isAdmin))
        {
            throw new ResourceNotFoundException(nameof(Booking), request.BookingId);
        }

        return new BookingDto(
            booking.Id,
            booking.Status.ToString(),
            booking.CreatedAt,
            booking.ExpiresAt,
            booking.Items.Select(i => new BookingItemDto(
                i.TicketType?.Id ?? Guid.Empty,
                i.TicketType?.Name ?? "Unknown",
                i.Quantity,
                i.TicketType?.Price ?? 0)).ToList(),
            booking.Tickets.Select(t => new TicketDto(t.TicketNumber, t.Status.ToString())).ToList()
        );
    }
}