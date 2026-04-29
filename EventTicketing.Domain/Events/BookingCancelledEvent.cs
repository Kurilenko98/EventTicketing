using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingCancelledEvent(
    Guid BookingId,
    IEnumerable<BookingItemInfo> Items) : INotification;