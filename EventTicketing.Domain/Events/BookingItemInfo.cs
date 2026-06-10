namespace EventTicketing.Domain.Events;

/// <summary>
/// Value object carrying the ticket type and quantity released by a cancelled
/// or expired booking.
/// </summary>
public record BookingItemInfo(Guid TicketTypeId, int Quantity);