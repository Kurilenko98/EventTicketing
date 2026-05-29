namespace EventTicketing.Presentation.Models.Requests
{
    /// <summary>
    /// Request body for creating a new booking.
    /// </summary>
    public record CreateBookingRequest(Guid EventId, Guid TicketTypeId, int Quantity);
}
