using EventTicketing.Application.Common.Models;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries;

public record GetMyBookingsQuery(Guid UserId,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PaginatedList<BookingSummaryDto>>;

public record BookingSummaryDto(Guid Id, string Status, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, int TotalQuantity, decimal TotalAmount);