using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Entities;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries;

public class GetMyBookingsQueryHandler : IRequestHandler<GetMyBookingsQuery, PaginatedList<BookingSummaryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public GetMyBookingsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<BookingSummaryDto>> Handle(GetMyBookingsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var query = _context.Query<Booking>()
            .Where(b => b.UserId == userId)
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