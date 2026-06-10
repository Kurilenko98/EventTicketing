using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Infrastructure.Extensions;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Queries;

/// <summary>
/// Handles the <see cref="GetMyBookingsQuery"/> by projecting booking summaries
/// for the specified user.
/// </summary>
public class GetMyBookingsQueryHandler : IRequestHandler<GetMyBookingsQuery, PaginatedList<BookingSummaryDto>>
{
    private readonly AppDbContext _context;

    /// <summary>
    /// Initializes a new instance with the database context.
    /// </summary>
    public GetMyBookingsQueryHandler(AppDbContext context) =>
        _context = context ?? throw new ArgumentNullException(nameof(context));

    /// <inheritdoc/>
    public async Task<PaginatedList<BookingSummaryDto>> Handle(GetMyBookingsQuery request, CancellationToken ct)
    {
        var query = _context.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == request.UserId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new BookingSummaryDto(
                b.Id,
                b.Status.ToString(),
                b.CreatedAt,
                b.ExpiresAt,
                b.Items.Sum(i => i.Quantity),
                b.Items.Sum(i => i.Quantity * i.PriceAtBooking)
            ));

        return await query.ToPaginatedListAsync(request.PageNumber, request.PageSize, ct);
    }
}