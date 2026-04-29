namespace EventTicketing.Domain.Events;

public record BookingItemInfo(Guid TicketTypeId, int Quantity);