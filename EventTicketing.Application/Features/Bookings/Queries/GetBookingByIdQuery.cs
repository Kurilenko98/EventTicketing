using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    /// <summary>
    /// Query to retrieve full details of a single booking.
    /// </summary>
    public record GetBookingByIdQuery(Guid BookingId) : IRequest<BookingDto>;

    /// <summary>
    /// Full booking details returned to the client.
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
    /// A line item within a booking, representing a ticket type reservation.
    /// </summary>
    public record BookingItemDto(Guid TicketTypeId, string TicketTypeName, int Quantity, decimal Price);

    /// <summary>
    /// A generated ticket after booking confirmation.
    /// </summary>
    public record TicketDto(string TicketNumber, string Status);
}