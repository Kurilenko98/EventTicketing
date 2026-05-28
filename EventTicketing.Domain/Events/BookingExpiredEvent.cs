using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingExpiredEvent(
    Guid BookingId,
    IReadOnlyList<BookingItemInfo> Items,
    IReadOnlySet<Guid> AffectedEventIds,
    Guid MessageId = default) : INotification, IHasMessageId;