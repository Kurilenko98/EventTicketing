using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public record GetBookingByIdQuery(Guid BookingId, Guid RequestingUserId, bool IsAdmin) : IRequest<BookingDto>;

    /// <summary>
    /// Full booking details.
    /// </summary>
    public record BookingDto(
        Guid Id,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset ExpiresAt,
        List<BookingItemDto> Items,
        List<TicketDto> Tickets
    );

    /// <summary>
    /// A line item within a booking.
    /// </summary>
    public record BookingItemDto(Guid TicketTypeId, string TicketTypeName, int Quantity, decimal Price);

    /// <summary>
    /// A generated ticket after booking confirmation.
    /// </summary>
    public record TicketDto(string TicketNumber, string Status);
}