using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingExpiredEvent(
    Guid BookingId,
    IEnumerable<BookingItemInfo> Items,
    HashSet<Guid> AffectedEventIds) : INotification;