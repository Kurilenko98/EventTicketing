using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Entities;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries;

public class GetUserBookingsQueryHandler : IRequestHandler<GetUserBookingsQuery, PaginatedList<BookingSummaryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetUserBookingsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<PaginatedList<BookingSummaryDto>> Handle(
        GetUserBookingsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Query<Booking>()
            .Where(b => b.UserId == request.UserId)
            .OrderByDescending(b => b.CreatedAt);

        var projected = query.Select(b => new BookingSummaryDto(
            b.Id,
            b.Status.ToString(),
            b.CreatedAt,
            b.ExpiresAt,
            b.Items.Sum(i => i.Quantity),
            b.Items.Sum(i => i.Quantity * i.TicketType!.Price)
        ));

        return await _context.ToPaginatedListAsync(projected, request.PageNumber, request.PageSize, cancellationToken);
    }
}