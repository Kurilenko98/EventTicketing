using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

/// <summary>
/// Handles the <see cref="GetBookingByIdQuery"/> by projecting the booking
/// details directly from the database.
/// </summary>
public sealed class GetBookingByIdQueryHandler : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes a new instance with the database context and current user service.
    /// </summary>
    public GetBookingByIdQueryHandler(AppDbContext context, ICurrentUserService currentUserService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    /// <inheritdoc/>
    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken ct)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var isAdmin = _currentUserService.IsInRole(Roles.Admin);

        // AsSplitQuery is used to prevent a Cartesian product between Items and Tickets.
        var booking = await _context.Bookings
            .AsSplitQuery()
            .Where(b => b.Id == request.BookingId && (b.UserId == userId || isAdmin))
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