using EventTicketing.Application.Common.Models;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries;

/// <summary>
/// Query to retrieve a paginated list of the current user's bookings.
/// </summary>
public record GetMyBookingsQuery(Guid UserId,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PaginatedList<BookingSummaryDto>>;

/// <summary>
/// Summary of a booking for list display.
/// </summary>
public record BookingSummaryDto(Guid Id, string Status, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, int TotalQuantity, decimal TotalAmount);