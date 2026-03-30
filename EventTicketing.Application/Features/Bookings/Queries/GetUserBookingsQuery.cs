using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public record GetUserBookingsQuery(Guid UserId) : IRequest<List<BookingSummaryDto>>;

    public record BookingSummaryDto(Guid Id, string Status, DateTime CreatedAt, DateTime ExpiresAt, int TotalQuantity, decimal TotalAmount);
}