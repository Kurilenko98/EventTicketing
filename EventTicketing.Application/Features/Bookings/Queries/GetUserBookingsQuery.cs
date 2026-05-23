using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Models;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public record GetUserBookingsQuery(Guid UserId, int PageNumber = 1, int PageSize = 20)
    : IRequest<PaginatedList<BookingSummaryDto>>, IUserRequest;


    /// <summary>
    /// Summary view of a booking for list display.
    /// </summary>
    public record BookingSummaryDto(Guid Id, string Status, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, int TotalQuantity, decimal TotalAmount);
}