using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Extensions;
using MediatR;

namespace EventTicketing.Infrastructure.Queries;

public class GetMyBookingsQueryHandler : IRequestHandler<GetMyBookingsQuery, PaginatedList<BookingSummaryDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly ICurrentUserService _currentUserService;

    public GetMyBookingsQueryHandler(IReadDbContext readDb, ICurrentUserService currentUserService)
    {
        _readDb = readDb;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<BookingSummaryDto>> Handle(GetMyBookingsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var query = _readDb.Set<Booking>()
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

        return await projected.ToPaginatedListAsync(request.PageNumber, request.PageSize, cancellationToken);
    }
}