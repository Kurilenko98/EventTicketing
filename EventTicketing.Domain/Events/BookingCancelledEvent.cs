using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

[OutboxEventKey("BookingCancelled")]
public record BookingCancelledEvent(Guid BookingId, IReadOnlyList<BookingItemInfo> Items)
    : INotification, IHasMessageId
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
}