using MediatR;

namespace EventTicketing.Application.Features.Bookings.Queries
{
    public record GetBookingByIdQuery(Guid BookingId) : IRequest<BookingDto>;

    public record BookingDto(
        Guid Id,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset ExpiresAt,
        List<BookingItemDto> Items,
        List<TicketDto> Tickets
    );

    public record BookingItemDto(Guid TicketTypeId, string TicketTypeName, int Quantity, decimal Price);
    public record TicketDto(string TicketNumber, string Status);
}