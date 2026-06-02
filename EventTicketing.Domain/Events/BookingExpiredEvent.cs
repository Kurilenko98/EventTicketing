using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingExpiredEvent(Guid BookingId, IReadOnlyList<BookingItemInfo> Items, IReadOnlySet<Guid> AffectedEventIds)
    : INotification, IHasMessageId
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
}