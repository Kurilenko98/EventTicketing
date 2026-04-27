using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public record GetUserBookingsQuery(Guid UserId) : IRequest<List<BookingSummaryDto>>;

    public record BookingSummaryDto(Guid Id, string Status, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, int TotalQuantity, decimal TotalAmount);
}